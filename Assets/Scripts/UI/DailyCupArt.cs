using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrawArrow
{
    /// <summary>Original vector-drawn Daily Challenge trophies. No imported artwork is used.</summary>
    public static partial class DailyCupArt
    {
        const int ArtWidth = 256, ArtHeight = 320;
        static readonly Texture2D[] cups = new Texture2D[52];
        static Texture2D gem;
        static readonly Color[] monthColors =
        {
            Ink.Hex("B8465A"), Ink.Hex("9C6CCB"), Ink.Hex("60BCCC"), Ink.Hex("B5D9EE"),
            Ink.Hex("49A580"), Ink.Hex("DEA0B4"), Ink.Hex("D94D63"), Ink.Hex("A5B951"),
            Ink.Hex("547ACB"), Ink.Hex("DC9862"), Ink.Hex("DDB34C"), Ink.Hex("4FAFA7")
        };

        public static void Draw(Rect rect, int year, int month, bool earned, bool annual = false)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0 || rect.height <= 0) return;
            float scale = Mathf.Min(rect.width / ArtWidth, rect.height / ArtHeight);
            var target = new Rect(rect.center.x - ArtWidth * scale * .5f,
                rect.center.y - ArtHeight * scale * .5f, ArtWidth * scale, ArtHeight * scale);
            month = Mathf.Clamp(month, 1, 12);
            int key = (year == 2027 ? 26 : 0) + (annual ? 24 : (month - 1) * 2) + (earned ? 1 : 0);
            if (!cups[key]) cups[key] = CreateCup(year, month, earned, annual);
            Color previous = GUI.color;
            GUI.DrawTexture(target, cups[key], ScaleMode.StretchToFill, true);
            if (!gem) gem = CreateGem();
            Color accent = annual ? Ink.Hex("EDBB59") : monthColors[Mathf.Clamp(month, 1, 12) - 1];
            if (!earned) accent = Ink.Hex("A5ABB3");
            GUI.color = previous * accent;
            GUI.DrawTexture(new Rect(target.x + 116 * scale, target.y + 253 * scale,
                24 * scale, 28 * scale), gem, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        static Texture2D CreateCup(int year, int month, bool earned, bool annual)
        {
            var canvas = new VectorCanvas(ArtWidth, ArtHeight);
            Color dark = Ink.Hex(earned ? "9D4D24" : "676F7B");
            Color middle = Ink.Hex(earned ? "E6A447" : "AAB0B8");
            Color light = Ink.Hex(earned ? "FFF0A6" : "D9DCE0");
            Color rim = Ink.Hex(earned ? "FFE298" : "C6CBD1");
            Color shadow = new Color(.18f, .16f, .22f, .13f);

            canvas.Ellipse(128, 296, annual ? 94 : 84, 12, shadow, shadow);
            if (annual)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var branch = Curve(new Vector2(128 + side * 48, 238), new Vector2(128 + side * 109, 191),
                        new Vector2(128 + side * 100, 117), new Vector2(128 + side * 76, 80), 22);
                    canvas.Stroke(branch, 3, middle);
                    for (int i = 0; i < 7; i++)
                    {
                        float y = 219 - i * 18;
                        float x = 128 + side * (65 + Mathf.Sin(i * .37f) * 29);
                        canvas.Polygon(new[] { new Vector2(x, y), new Vector2(x + side * 22, y - 13),
                            new Vector2(x + side * 21, y - 24), new Vector2(x + side * 6, y - 20) },
                            light, middle);
                    }
                }
            }

            // A broad, layered plinth keeps the trophy recognizable at calendar icon sizes.
            canvas.Polygon(Points(55, 269, 201, 269, 211, 284, 206, 292, 50, 292, 45, 284), dark, middle);
            canvas.Ellipse(128, 282, 83, 11, middle, dark);
            canvas.Polygon(Points(64, 243, 192, 243, 201, 276, 191, 283, 65, 283, 55, 276), light, middle);
            canvas.Polygon(Points(64, 243, 79, 246, 73, 276, 61, 277), rim, middle);
            canvas.Polygon(Points(172, 247, 192, 243, 201, 276, 187, 280), middle, dark);
            canvas.Ellipse(128, 243, 64, 12, rim, middle);
            canvas.Ellipse(128, 241, 51, 7, light, middle);
            canvas.Ellipse(128, 232, 43, 11, middle, dark);
            canvas.Polygon(Points(94, 217, 162, 217, 170, 232, 86, 232), light, middle);
            canvas.Ellipse(128, 217, 34, 8, rim, middle);

            if (year == 2027 && !annual)
                Draw2027Sculpture(canvas, month, dark, middle, light, rim);
            else if (month == 1 || annual)
            {
                // The arrow grows out of a curved stem. Its sides and bevels are separate
                // original paths, rather than a flat arrow icon placed on a standard cup.
                var silhouette = new List<Vector2>
                {
                    new Vector2(130, 29), new Vector2(187, 99), new Vector2(155, 94)
                };
                AppendCurve(silhouette, new Vector2(155, 94), new Vector2(157, 132),
                    new Vector2(143, 161), new Vector2(130, 184), 16);
                AppendCurve(silhouette, new Vector2(130, 184), new Vector2(118, 204),
                    new Vector2(136, 212), new Vector2(149, 218), 10);
                AppendCurve(silhouette, new Vector2(149, 218), new Vector2(130, 233),
                    new Vector2(100, 220), new Vector2(95, 200), 12);
                AppendCurve(silhouette, new Vector2(95, 200), new Vector2(87, 166),
                    new Vector2(123, 142), new Vector2(119, 101), 20);
                silhouette.Add(new Vector2(83, 112));

                var extrusion = new Vector2[silhouette.Count];
                for (int i = 0; i < extrusion.Length; i++) extrusion[i] = silhouette[i] + new Vector2(5, 4);
                canvas.Polygon(extrusion, middle, dark);
                canvas.Polygon(silhouette.ToArray(), light, middle);

                var rightFace = new List<Vector2> { new Vector2(130, 29), new Vector2(187, 99), new Vector2(155, 94) };
                AppendCurve(rightFace, new Vector2(155, 94), new Vector2(157, 132), new Vector2(143, 161), new Vector2(130, 184), 16);
                AppendCurve(rightFace, new Vector2(130, 184), new Vector2(118, 204), new Vector2(136, 212), new Vector2(149, 218), 10);
                rightFace.Add(new Vector2(126, 214));
                AppendCurve(rightFace, new Vector2(126, 214), new Vector2(100, 193), new Vector2(149, 143), new Vector2(138, 84), 22);
                rightFace.Add(new Vector2(161, 89));
                canvas.Polygon(rightFace.ToArray(), middle, dark);
                canvas.Polygon(Points(130, 29, 136, 43, 97, 103, 83, 112), rim, light);
                canvas.Stroke(Curve(new Vector2(124, 107), new Vector2(125, 146),
                    new Vector2(93, 175), new Vector2(108, 197), 24), 3.5f, light);
                canvas.Stroke(Curve(new Vector2(109, 202), new Vector2(116, 214),
                    new Vector2(132, 220), new Vector2(144, 218), 12), 2.3f, rim);
                canvas.Stroke(Points(56, 283, 201, 283), 2.3f, rim);

            }
            else DrawMonthlySculpture(canvas, month, dark, middle, light, rim);

            // A small recessed jewel is tinted per calendar month at draw time.
            canvas.Polygon(Points(128, 248, 144, 258, 142, 274, 128, 285, 114, 274, 112, 258), dark, middle);
            canvas.Polygon(Points(128, 250, 142, 259, 140, 273, 128, 283, 116, 273, 114, 259), rim, light);
            if (earned)
            {
                Star(canvas, 63, 77, annual ? 11 : 8, light);
                Star(canvas, 194, 169, 6, rim);
            }
            return canvas.ToTexture("Daily trophy " + year + " month " + month + " " + (earned ? "earned gold" : "unearned gray") + (annual ? " annual" : ""));
        }

        static void DrawMonthlySculpture(VectorCanvas canvas, int month, Color dark, Color metal, Color light, Color rim)
        {
            // Each month has a different silhouette, not just a different material.
            void Relief(Vector2[] outline)
            {
                var side = Array.ConvertAll(outline, point => point + new Vector2(5, 5));
                canvas.Polygon(side, metal, dark);
                canvas.Polygon(outline, light, metal);
            }
            void Stem() => Relief(Points(119, 164, 137, 164, 144, 215, 112, 215));
            void Disc(float x, float y, float rx, float ry)
            {
                canvas.Ellipse(x + 4, y + 5, rx, ry, metal, dark);
                canvas.Ellipse(x, y, rx, ry, light, metal);
            }
            switch (month)
            {
                case 2: // Heart: two curved lobes taper into a single point.
                    Stem();
                    var heart = new List<Vector2> { new Vector2(128, 78) };
                    AppendCurve(heart, heart[0], new Vector2(80, 10), new Vector2(15, 83), new Vector2(71, 137), 24);
                    AppendCurve(heart, new Vector2(71, 137), new Vector2(85, 155), new Vector2(113, 174), new Vector2(128, 191), 12);
                    AppendCurve(heart, new Vector2(128, 191), new Vector2(143, 174), new Vector2(171, 155), new Vector2(185, 137), 12);
                    AppendCurve(heart, new Vector2(185, 137), new Vector2(241, 83), new Vector2(176, 10), new Vector2(128, 78), 24);
                    Relief(heart.ToArray());
                    canvas.Stroke(Curve(new Vector2(70, 105), new Vector2(49, 73), new Vector2(84, 52), new Vector2(106, 73), 16), 5, rim);
                    break;
                case 3: // Four-leaf clover.
                    Stem();
                    Disc(99, 85, 38, 39); Disc(157, 85, 38, 39);
                    Disc(99, 142, 38, 39); Disc(157, 142, 38, 39);
                    canvas.Ellipse(128, 113, 18, 18, rim, metal);
                    break;
                case 4: // Tulip, with leaves and a scalloped flower crown.
                    Stem();
                    Relief(Points(126, 202, 87, 188, 67, 151, 105, 165));
                    Relief(Points(130, 202, 163, 185, 184, 144, 149, 164));
                    Relief(Points(70, 65, 99, 86, 128, 38, 157, 86, 186, 65, 178, 133, 153, 161, 103, 161, 78, 133));
                    canvas.Stroke(Curve(new Vector2(128, 66), new Vector2(107, 108), new Vector2(112, 136), new Vector2(128, 154), 20), 4, rim);
                    break;
                case 5: // Butterfly: four wings and antennae.
                    Stem();
                    Relief(Points(124, 117, 83, 59, 41, 40, 49, 109, 87, 143, 54, 159, 69, 193, 103, 181, 128, 142));
                    Relief(Points(132, 117, 173, 59, 215, 40, 207, 109, 169, 143, 202, 159, 187, 193, 153, 181, 128, 142));
                    canvas.Stroke(Points(114, 70, 127, 94, 142, 70), 4, dark);
                    Disc(128, 126, 9, 51);
                    break;
                case 6: // Sunburst.
                    Stem();
                    var rays = new Vector2[32];
                    for (int i = 0; i < rays.Length; i++)
                    {
                        float angle = i * Mathf.PI / 16;
                        float radius = i % 2 == 0 ? 83 : 61;
                        rays[i] = new Vector2(128 + Mathf.Cos(angle) * radius, 116 + Mathf.Sin(angle) * radius);
                    }
                    Relief(rays); Disc(128, 116, 45, 45);
                    canvas.Ellipse(116, 102, 18, 10, rim, light);
                    break;
                case 7: // Flame.
                    var flame = new List<Vector2> { new Vector2(144, 29) };
                    AppendCurve(flame, flame[0], new Vector2(149, 82), new Vector2(76, 84), new Vector2(98, 126), 20);
                    flame.AddRange(Points(69, 107, 62, 148));
                    AppendCurve(flame, new Vector2(62, 148), new Vector2(56, 236), new Vector2(202, 236), new Vector2(194, 142), 25);
                    flame.AddRange(Points(178, 99, 158, 125));
                    AppendCurve(flame, new Vector2(158, 125), new Vector2(177, 83), new Vector2(160, 53), new Vector2(144, 29), 20);
                    Relief(flame.ToArray());
                    Relief(Points(133, 117, 118, 162, 101, 178, 111, 201, 139, 207, 154, 184, 146, 155));
                    break;
                case 8: // Sailboat with two asymmetric sails and a broad hull.
                    canvas.Stroke(Points(128, 38, 128, 186), 7, dark);
                    Relief(Points(116, 48, 116, 168, 47, 168));
                    Relief(Points(140, 72, 207, 168, 140, 168));
                    Relief(Points(42, 183, 213, 183, 184, 215, 74, 215));
                    canvas.Stroke(Points(64, 191, 190, 191), 4, rim);
                    break;
                case 9: // Open book.
                    Stem();
                    Relief(Points(42, 65, 89, 69, 128, 89, 167, 69, 214, 65, 214, 185, 166, 184, 128, 204, 90, 184, 42, 185));
                    canvas.Stroke(Points(128, 93, 128, 191), 5, dark);
                    for (int row = 0; row < 4; row++)
                    {
                        float y = 100 + row * 21;
                        canvas.Stroke(Points(58, y, 87, y + 2, 111, y + 12), 3, rim);
                        canvas.Stroke(Points(145, y + 12, 169, y + 2, 198, y), 3, rim);
                    }
                    break;
                case 10: // Pumpkin, with rounded ribs and a bent stalk.
                    Relief(Points(119, 79, 119, 42, 146, 31, 155, 43, 136, 52, 137, 79));
                    Disc(91, 145, 45, 64); Disc(165, 145, 45, 64); Disc(128, 145, 38, 70);
                    canvas.Stroke(Curve(new Vector2(121, 92), new Vector2(103, 121), new Vector2(108, 173), new Vector2(123, 194), 24), 4, rim);
                    break;
                case 11: // Maple leaf.
                    Stem();
                    Relief(Points(128, 32, 147, 80, 168, 64, 164, 106, 206, 86, 192, 131, 216, 140,
                        171, 171, 178, 194, 134, 182, 128, 211, 121, 182, 78, 194, 85, 171, 40, 140,
                        64, 131, 50, 86, 92, 106, 88, 64, 109, 80));
                    canvas.Stroke(Points(128, 63, 128, 191), 4, rim);
                    canvas.Stroke(Points(76, 120, 128, 161, 180, 120), 3, rim);
                    break;
                case 12: // Six-point snow crystal.
                    Stem();
                    for (int arm = 0; arm < 6; arm++)
                    {
                        float angle = arm * Mathf.PI / 3 - Mathf.PI / 2;
                        var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        var side = new Vector2(-direction.y, direction.x);
                        var center = new Vector2(128, 119);
                        Relief(new[] { center + side * 7, center + direction * 86 + side * 6,
                            center + direction * 94, center + direction * 86 - side * 6, center - side * 7 });
                        foreach (float distance in new[] { 42f, 66f })
                        {
                            var joint = center + direction * distance;
                            canvas.Stroke(new[] { joint + direction * 13 + side * 19, joint, joint + direction * 13 - side * 19 }, 7, metal);
                            canvas.Stroke(new[] { joint + direction * 13 + side * 19, joint, joint + direction * 13 - side * 19 }, 3, rim);
                        }
                    }
                    Disc(128, 119, 17, 17);
                    break;
            }
        }

        static Texture2D CreateGem()
        {
            var canvas = new VectorCanvas(24, 28);
            canvas.Polygon(Points(12, 0, 24, 8, 22, 20, 12, 28, 2, 20, 0, 8), Color.white, Ink.Hex("79879B"));
            canvas.Polygon(Points(12, 0, 0, 8, 7, 11, 12, 6), Color.white, Color.white);
            canvas.Polygon(Points(12, 6, 19, 11, 17, 19, 12, 23, 7, 19, 7, 11), Color.white, Ink.Hex("B7C6DA"));
            canvas.Polygon(Points(19, 11, 24, 8, 22, 20, 12, 28, 17, 19), Ink.Hex("B6C6DC"), Ink.Hex("66788F"));
            return canvas.ToTexture("Daily monthly jewel");
        }

        static void Star(VectorCanvas canvas, float x, float y, float size, Color color)
            => canvas.Polygon(Points(x, y-size, x+size*.25f, y-size*.25f, x+size, y,
                x+size*.25f, y+size*.25f, x, y+size, x-size*.25f, y+size*.25f,
                x-size, y, x-size*.25f, y-size*.25f), color, color);

        static Vector2[] Points(params float[] values)
        {
            var points = new Vector2[values.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(values[i * 2], values[i * 2 + 1]);
            return points;
        }

        static Vector2[] Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int segments)
        {
            var result = new List<Vector2> { a };
            AppendCurve(result, a, b, c, d, segments);
            return result.ToArray();
        }

        static void AppendCurve(List<Vector2> target, Vector2 a, Vector2 b, Vector2 c, Vector2 d, int segments)
        {
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments, u = 1 - t;
                target.Add(u*u*u*a + 3*u*u*t*b + 3*u*t*t*c + t*t*t*d);
            }
        }

        // Original vector paths are rasterized only once per monthly shape/state.
        // At most 52 small textures (about 16 MB) and one shared jewel are cached.
        sealed class VectorCanvas
        {
            const int Samples = 2;
            readonly int width, height, sampleWidth;
            readonly Color[] pixels;
            readonly List<float> intersections = new List<float>();

            public VectorCanvas(int width, int height)
            {
                this.width = width; this.height = height; sampleWidth = width * Samples;
                pixels = new Color[sampleWidth * height * Samples];
            }

            public void Polygon(Vector2[] points, Color top, Color bottom)
            {
                float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
                foreach (var p in points) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
                int first = Mathf.Clamp(Mathf.FloorToInt(minY * Samples), 0, height * Samples - 1);
                int last = Mathf.Clamp(Mathf.CeilToInt(maxY * Samples), 0, height * Samples - 1);
                for (int y = first; y <= last; y++)
                {
                    float py = (y + .5f) / Samples;
                    intersections.Clear();
                    for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                    {
                        var a = points[i]; var b = points[j];
                        if ((a.y > py) == (b.y > py)) continue;
                        intersections.Add(a.x + (py - a.y) * (b.x - a.x) / (b.y - a.y));
                    }
                    intersections.Sort();
                    Color shade = Color.Lerp(top, bottom, Mathf.InverseLerp(minY, maxY, py));
                    for (int i = 0; i + 1 < intersections.Count; i += 2)
                    {
                        int left = Mathf.Clamp(Mathf.CeilToInt(intersections[i] * Samples - .5f), 0, sampleWidth);
                        int right = Mathf.Clamp(Mathf.CeilToInt(intersections[i + 1] * Samples - .5f), 0, sampleWidth);
                        for (int x = left; x < right; x++) Blend(x, y, shade);
                    }
                }
            }

            public void Ellipse(float cx, float cy, float rx, float ry, Color top, Color bottom)
            {
                var points = new Vector2[64];
                for (int i = 0; i < points.Length; i++)
                {
                    float angle = i * Mathf.PI * 2 / points.Length;
                    points[i] = new Vector2(cx + Mathf.Cos(angle) * rx, cy + Mathf.Sin(angle) * ry);
                }
                Polygon(points, top, bottom);
            }

            public void Stroke(Vector2[] points, float thickness, Color color)
            {
                for (int i = 1; i < points.Length; i++)
                {
                    var direction = (points[i] - points[i - 1]).normalized;
                    var offset = new Vector2(-direction.y, direction.x) * thickness * .5f;
                    Polygon(new[] { points[i - 1] + offset, points[i] + offset,
                        points[i] - offset, points[i - 1] - offset }, color, color);
                    Ellipse(points[i].x, points[i].y, thickness * .5f, thickness * .5f, color, color);
                }
            }

            void Blend(int x, int y, Color source)
            {
                int index = y * sampleWidth + x;
                Color destination = pixels[index];
                float alpha = source.a + destination.a * (1 - source.a);
                if (alpha <= 0) return;
                pixels[index] = new Color((source.r * source.a + destination.r * destination.a * (1-source.a)) / alpha,
                    (source.g * source.a + destination.g * destination.a * (1-source.a)) / alpha,
                    (source.b * source.a + destination.b * destination.a * (1-source.a)) / alpha, alpha);
            }

            public Texture2D ToTexture(string name)
            {
                var result = new Color32[width * height];
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
                {
                    Color sum = Color.clear;
                    for (int sy = 0; sy < Samples; sy++) for (int sx = 0; sx < Samples; sx++)
                    {
                        Color p = pixels[(y * Samples + sy) * sampleWidth + x * Samples + sx];
                        sum.r += p.r * p.a; sum.g += p.g * p.a; sum.b += p.b * p.a; sum.a += p.a;
                    }
                    if (sum.a > 0) { sum.r /= sum.a; sum.g /= sum.a; sum.b /= sum.a; }
                    sum.a /= Samples * Samples;
                    result[(height - 1 - y) * width + x] = sum;
                }
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                texture.SetPixels32(result); texture.Apply(false, true);
                return texture;
            }
        }
    }
}
