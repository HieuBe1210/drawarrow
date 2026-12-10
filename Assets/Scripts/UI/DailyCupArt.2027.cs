using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrawArrow
{
    public static partial class DailyCupArt
    {
        static void Draw2027Sculpture(VectorCanvas canvas, int month, Color dark, Color metal, Color light, Color rim)
        {
            void Relief(Vector2[] outline)
            {
                canvas.Polygon(Array.ConvertAll(outline, p => p + new Vector2(5, 5)), metal, dark);
                canvas.Polygon(outline, light, metal);
            }
            void Stem() => Relief(Points(119, 165, 137, 165, 144, 215, 112, 215));
            void Disc(float x, float y, float rx, float ry)
            {
                canvas.Ellipse(x + 4, y + 5, rx, ry, metal, dark);
                canvas.Ellipse(x, y, rx, ry, light, metal);
            }
            switch (month)
            {
                case 1: // Faceted diamond.
                    Stem();
                    Relief(Points(77, 48, 179, 48, 216, 100, 128, 200, 40, 100));
                    canvas.Polygon(Points(98, 100, 158, 100, 128, 200), rim, metal);
                    canvas.Polygon(Points(77, 48, 98, 100, 40, 100), light, dark);
                    canvas.Polygon(Points(179, 48, 216, 100, 158, 100), metal, dark);
                    canvas.Stroke(Points(77, 48, 128, 73, 179, 48), 3, rim);
                    canvas.Stroke(Points(40, 100, 216, 100), 3, rim);
                    break;
                case 2: // Royal crown.
                    Stem();
                    Relief(Points(49, 75, 91, 119, 128, 50, 165, 119, 207, 75, 188, 188, 68, 188));
                    Disc(49, 70, 11, 11); Disc(128, 46, 12, 12); Disc(207, 70, 11, 11);
                    canvas.Stroke(Points(72, 165, 184, 165), 8, rim);
                    canvas.Polygon(Points(128, 123, 140, 139, 128, 153, 116, 139), metal, dark);
                    break;
                case 3: // Shooting star with sweeping tails.
                    Relief(Points(62, 214, 84, 174, 143, 90, 129, 164, 103, 203));
                    Relief(Points(91, 215, 139, 151, 166, 94, 166, 171, 131, 214));
                    var star = new Vector2[10];
                    for (int i = 0; i < star.Length; i++)
                    {
                        float a = -Mathf.PI / 2 + i * Mathf.PI / 5;
                        float r = i % 2 == 0 ? 61 : 28;
                        star[i] = new Vector2(146 + Mathf.Cos(a) * r, 90 + Mathf.Sin(a) * r);
                    }
                    Relief(star);
                    canvas.Stroke(Points(137, 72, 146, 48, 158, 77), 3, rim);
                    break;
                case 4: // Crescent moon; the inner curve leaves a real transparent opening.
                    Stem();
                    var moon = new List<Vector2> { new Vector2(159, 37) };
                    AppendCurve(moon, moon[0], new Vector2(23, 14), new Vector2(25, 208), new Vector2(164, 197), 40);
                    AppendCurve(moon, new Vector2(164, 197), new Vector2(70, 168), new Vector2(80, 65), new Vector2(159, 37), 32);
                    Relief(moon.ToArray());
                    Star(canvas, 181, 94, 22, rim); Star(canvas, 160, 145, 10, light);
                    break;
                case 5: // Mountain peaks.
                    Relief(Points(37, 211, 88, 95, 111, 141, 151, 36, 222, 211));
                    canvas.Polygon(Points(151, 36, 151, 211, 222, 211), metal, dark);
                    canvas.Polygon(Points(128, 96, 151, 36, 176, 96, 158, 85, 147, 105, 139, 87), rim, light);
                    canvas.Polygon(Points(69, 137, 88, 95, 108, 135, 88, 122), rim, light);
                    break;
                case 6: // Anchor with an open eye and curved flukes.
                    canvas.Stroke(Curve(new Vector2(51, 147), new Vector2(53, 231), new Vector2(203, 231), new Vector2(205, 147), 32), 17, metal);
                    canvas.Stroke(Curve(new Vector2(54, 148), new Vector2(56, 220), new Vector2(200, 220), new Vector2(202, 148), 32), 5, rim);
                    Relief(Points(118, 80, 138, 80, 138, 203, 128, 220, 118, 203));
                    Relief(Points(75, 105, 181, 105, 181, 119, 75, 119));
                    var ring = new Vector2[49];
                    for (int i = 0; i < ring.Length; i++) { float a = i * Mathf.PI / 24; ring[i] = new Vector2(128 + Mathf.Cos(a) * 23, 57 + Mathf.Sin(a) * 23); }
                    canvas.Stroke(ring, 11, metal); canvas.Stroke(ring, 3, rim);
                    Relief(Points(36, 155, 53, 130, 76, 161)); Relief(Points(180, 161, 203, 130, 220, 155));
                    break;
                case 7: // Scallop shell.
                    Stem();
                    var shell = new List<Vector2> { new Vector2(128, 202) };
                    for (int i = 0; i <= 48; i++)
                    {
                        float a = Mathf.PI + i * Mathf.PI / 48;
                        float r = 85 + 6 * Mathf.Cos(i * Mathf.PI / 4);
                        shell.Add(new Vector2(128 + Mathf.Cos(a) * r, 137 + Mathf.Sin(a) * r));
                    }
                    Relief(shell.ToArray());
                    for (int i = 1; i <= 5; i++)
                    {
                        float a = Mathf.PI + i * Mathf.PI / 6;
                        canvas.Stroke(new[] { new Vector2(128, 191), new Vector2(128 + Mathf.Cos(a) * 72, 137 + Mathf.Sin(a) * 72) }, 3, rim);
                    }
                    break;
                case 8: // Lighthouse.
                    Relief(Points(104, 91, 152, 91, 176, 214, 80, 214));
                    canvas.Polygon(Points(128, 91, 152, 91, 176, 214, 128, 214), metal, dark);
                    Relief(Points(91, 63, 165, 63, 165, 96, 91, 96));
                    Relief(Points(83, 62, 128, 26, 173, 62));
                    canvas.Polygon(Points(113, 68, 143, 68, 143, 88, 113, 88), dark, metal);
                    canvas.Stroke(Points(100, 129, 156, 129), 9, rim);
                    canvas.Stroke(Points(91, 175, 165, 175), 9, rim);
                    break;
                case 9: // Lyre with visible strings and an open center.
                    Stem();
                    canvas.Stroke(Curve(new Vector2(62, 69), new Vector2(70, 235), new Vector2(186, 235), new Vector2(194, 69), 36), 20, metal);
                    canvas.Stroke(Curve(new Vector2(62, 69), new Vector2(70, 225), new Vector2(186, 225), new Vector2(194, 69), 36), 5, rim);
                    Relief(Points(58, 75, 198, 75, 190, 94, 66, 94));
                    Disc(62, 58, 18, 20); Disc(194, 58, 18, 20);
                    for (int x = 96; x <= 160; x += 16) canvas.Stroke(Points(x, 94, x, 176), 3, light);
                    break;
                case 10: // Acorn.
                    Relief(Points(122, 84, 122, 44, 142, 36, 148, 48, 136, 55, 136, 84));
                    Disc(128, 148, 56, 65);
                    Disc(128, 103, 69, 30);
                    canvas.Stroke(Points(70, 113, 186, 113), 5, rim);
                    for (int i = 0; i < 5; i++)
                        canvas.Stroke(Points(85 + i * 18, 84, 105 + i * 15, 110), 3, dark);
                    break;
                case 11: // Lantern with open frame and a glowing central flame.
                    canvas.Stroke(Curve(new Vector2(108, 54), new Vector2(86, 16), new Vector2(170, 16), new Vector2(148, 54), 24), 7, metal);
                    Relief(Points(78, 81, 128, 48, 178, 81));
                    Relief(Points(78, 81, 91, 81, 97, 197, 84, 197));
                    Relief(Points(165, 81, 178, 81, 172, 197, 159, 197));
                    Relief(Points(81, 195, 175, 195, 187, 215, 69, 215));
                    Relief(Points(128, 105, 148, 148, 143, 174, 128, 184, 110, 171, 109, 147));
                    break;
                case 12: // Wrapped gift with two ribbon loops.
                    Relief(Points(60, 105, 196, 105, 196, 210, 60, 210));
                    canvas.Polygon(Points(174, 105, 196, 105, 196, 210, 174, 210), metal, dark);
                    Relief(Points(52, 94, 204, 94, 204, 118, 52, 118));
                    canvas.Polygon(Points(116, 96, 140, 96, 140, 210, 116, 210), rim, light);
                    var bow = new List<Vector2> { new Vector2(128, 93) };
                    AppendCurve(bow, bow[0], new Vector2(31, 103), new Vector2(55, 8), new Vector2(128, 93), 30);
                    AppendCurve(bow, new Vector2(128, 93), new Vector2(201, 8), new Vector2(225, 103), new Vector2(128, 93), 30);
                    Relief(bow.ToArray()); Disc(128, 89, 15, 13);
                    break;
            }
        }
    }
}
