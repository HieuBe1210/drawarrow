using UnityEngine;

namespace DrawArrow
{
    internal static class CircuitStyle
    {
        internal static int Theme { get => Mathf.Clamp(PlayerPrefs.GetInt("drawarrow.artTheme", 0), 0, 2);
            set { PlayerPrefs.SetInt("drawarrow.artTheme", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); } }

        internal static bool Beige => Theme == 0;
        static Color Palette(string beige, string mint, string night) =>
            Ink.Hex(Theme switch { 0 => beige, 1 => mint, _ => night });

        internal static Color ThemeBackground(int theme) =>
            theme == 2 ? Ink.Hex("1B2033") : theme == 1 ? Ink.Hex("EDF4F4") : Ink.Hex("F3E9D8");
        internal static Color Background => ThemeBackground(Theme);
        internal static Color Foreground => Palette("503923", "252D42", "F2F3FA");
        internal static Color Accent => Palette("944A1D", "45488E", "666ABC");
        internal static Color ArrowInk => Palette("67472D", "414580", "D5D8FA");

        // One stable color per material keeps neighboring paths reading as a
        // single part of the picture, rather than a patchwork of arrow shades.
        static readonly Color[] ShapePalette =
        {
            Ink.Hex("C83D43"), Ink.Hex("BF542E"), Ink.Hex("A96B16"),
            Ink.Hex("8A791B"), Ink.Hex("60852B"), Ink.Hex("318451"),
            Ink.Hex("248775"), Ink.Hex("267F9D"), Ink.Hex("376CB0"),
            Ink.Hex("6559AE"), Ink.Hex("964BA0"), Ink.Hex("BA427A")
        };
        static readonly System.Collections.Generic.Dictionary<int, Color> shapeInkCache = new();

        internal static Color ShapeArrowInk(int rgb, int theme)
        {
            int key = rgb | (theme << 24);
            if (shapeInkCache.TryGetValue(key, out var cached)) return cached;
            var source = (Color)new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            Color.RGBToHSV(source, out float hue, out float saturation, out float value);
            Color color;
            // These four source inks are alternating decorative shades on
            // monochrome icons. Unify them so they reveal the silhouette.
            if (rgb is 0x3C527D or 0x6275A6 or 0x6E6098 or 0x538093)
                color = Ink.Hex(theme == 0 ? "67472D" : "355F88");
            else if (saturation < .42f)
                color = theme == 0 ? Ink.Hex(value >= .6f ? "896644" : "513B29")
                    : value >= .6f ? Ink.Hex("788B9F") : Ink.Hex("34475C");
            else if (hue >= .04f && hue < .14f && value < .68f)
                color = Ink.Hex("885631");
            else
            {
                color = ShapePalette[0];
                float nearest = float.MaxValue;
                foreach (var candidate in ShapePalette)
                {
                    Color.RGBToHSV(candidate, out float candidateHue, out _, out _);
                    float distance = Mathf.Abs(hue - candidateHue);
                    distance = Mathf.Min(distance, 1 - distance);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    color = candidate;
                }
            }

            // Keep the material hue while making every stroke visible on the
            // selected background, including the dark theme.
            float background = ShapeLuminance(ThemeBackground(theme));
            Color target = theme == 2 ? Color.white : Color.black;
            const float minimumContrast = 4.5f;
            if (ShapeContrast(color, background) < minimumContrast)
            {
                float low = 0, high = 1;
                for (int step = 0; step < 12; step++)
                {
                    float middle = (low + high) * .5f;
                    if (ShapeContrast(Color.Lerp(color, target, middle), background) < minimumContrast) low = middle;
                    else high = middle;
                }
                color = Color.Lerp(color, target, high);
            }
            shapeInkCache[key] = color;
            return color;
        }

        static float ShapeLuminance(Color color)
        {
            float Linear(float channel) => channel <= .04045f ? channel / 12.92f : Mathf.Pow((channel + .055f) / 1.055f, 2.4f);
            return .2126f * Linear(color.r) + .7152f * Linear(color.g) + .0722f * Linear(color.b);
        }

        static float ShapeContrast(Color color, float background)
        {
            float luminance = ShapeLuminance(color);
            return (Mathf.Max(luminance, background) + .05f) / (Mathf.Min(luminance, background) + .05f);
        }
        internal static Color Panel => Palette("FFF9EE", "FCFBFD", "292F46");
        internal static Color SoftControl => Palette("E9D9C1", "E3E4EB", "363D57");
        internal static Color ControlInk => Palette("694E33", "404861", "E1E4F6");
        internal static Color Teal => Ink.Hex(Beige ? "56673D" : "317C83");
        internal static Color Heart => Ink.Hex(Beige ? "D45142" : "EA536A");
        internal static Color Success => Ink.Hex("496839");
        internal static Color TutorialShade(float opacity) => Beige
            ? new Color(.15f, .10f, .06f, opacity) : new Color(.06f, .05f, .10f, opacity);

        internal static void RaisedCard(Rect rect, Color fill, float radius)
        {
            Ink.Card(new Rect(rect.x, rect.y + 9, rect.width, rect.height),
                Ink.WithAlpha(Foreground, .10f), radius);
            Ink.Card(rect, fill, radius);
        }

        internal static bool Button(Rect rect, string label, Color color, int size) =>
            Ink.Button(rect, label, color, Color.white, size);

        internal static bool IconButton(Rect rect, string icon, string caption = null) =>
            Ink.Button(rect, caption ?? Glyph(icon), Accent, Color.white,
                Mathf.RoundToInt((caption == null ? 42 : 26) * Mathf.Min(rect.width, rect.height) / 94));

        static string Glyph(string icon)
        {
            switch (icon)
            {
                case "CommonIconBack": return "←";
                case "CommonIconSet": return "Ⅱ";
                case "CommonIconHint": return "?";
                case "Sound": return "♪";
                case "vibrations": return "≈";
                case "RiBtnStar": return "★";
                case "Arrow_head_black": return "→";
                default: return "↻";
            }
        }

        internal static void Draw(string name, Rect rect, Color? tint = null, bool fit = false, bool slice = false)
        {
            var color = tint ?? Foreground;
            if (name == "CommonIconHeart1")
            {
                var heart = Heart;
                heart.a = color.a;
                Ink.Heart(rect, heart);
            }
            else if (slice || name == "goal_icon_bg") Ink.Card(rect, color, Mathf.Min(22, rect.height / 3));
            else Ink.TextAt(rect, Glyph(name), Mathf.Max(12, Mathf.RoundToInt(Mathf.Min(rect.width, rect.height) * .75f)),
                color, TextAnchor.MiddleCenter, true);
        }

        internal static void ArrowHead(Vector2 tip, Vector2 direction, float length, float width, Color color)
        {
            var side = new Vector2(-direction.y, direction.x) * (length * .42f);
            var back = tip - direction * length;
            Ink.Line(back + side, tip, width, color);
            Ink.Line(tip, back - side, width, color);
        }
    }
}
