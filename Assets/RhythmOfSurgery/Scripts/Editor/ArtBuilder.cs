using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Potter.EditorTools
{
    /// <summary>
    /// Cuts the pictures in Art/Source~ into the sprites the game moves, and fills Resources/GameArt.
    /// All coordinates are source picture pixels, counted from the top-left corner.
    /// </summary>
    public static class ArtBuilder
    {
        private const string Root = "Assets/RhythmOfSurgery";
        private const string Source = Root + "/Art/Source~";
        private const string Output = Root + "/Art/Generated";
        private const string ArtPath = Root + "/Resources/GameArt.asset";

        private static readonly string[] Colours = { "green", "blue", "purple", "pink" };

        /// <summary>A picture with row 0 at the top.</summary>
        private sealed class Pic
        {
            public readonly int w, h;
            public readonly Color32[] p;

            public Pic(int w, int h)
            {
                this.w = w;
                this.h = h;
                p = new Color32[w * h];
            }

            public Color32 this[int x, int y]
            {
                get => p[y * w + x];
                set => p[y * w + x] = value;
            }

            public static Pic Load(string name)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.LoadImage(File.ReadAllBytes($"{Source}/{name}"));
                var pic = new Pic(texture.width, texture.height);
                var raw = texture.GetPixels32();
                for (var y = 0; y < pic.h; y++)
                    Array.Copy(raw, (pic.h - 1 - y) * pic.w, pic.p, y * pic.w, pic.w);
                UnityEngine.Object.DestroyImmediate(texture);
                return pic;
            }

            public void Save(string path)
            {
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var raw = new Color32[w * h];
                for (var y = 0; y < h; y++) Array.Copy(p, y * w, raw, (h - 1 - y) * w, w);
                texture.SetPixels32(raw);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private struct Saved
        {
            public string path;
            public Vector2 pivot;
        }

        private static readonly List<Saved> saved = new List<Saved>();

        private static string Save(Pic pic, string name, Vector2? pivot = null)
        {
            var path = $"{Output}/{name}.png";
            pic.Save(path);
            saved.Add(new Saved { path = path, pivot = pivot ?? new Vector2(0.5f, 0.5f) });
            return path;
        }

        // ---------------------------------------------------------------- shapes

        private static Vector2[] Poly(params float[] xy)
        {
            var points = new Vector2[xy.Length / 2];
            for (var i = 0; i < points.Length; i++) points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return points;
        }

        private static bool Inside(Vector2[] poly, float x, float y)
        {
            var inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if (poly[i].y > y != poly[j].y > y
                    && x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        private static float EdgeDistance(Vector2[] poly, float x, float y)
        {
            var best = float.MaxValue;
            var p = new Vector2(x, y);
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                best = Mathf.Min(best, SegmentDistance(p, poly[j], poly[i]));
            return best;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return (p - a - ab * t).magnitude;
        }

        /// <summary>The polygon, grown by the given number of pixels.</summary>
        private static bool[] Mask(int w, int h, Vector2[] poly, float grow)
        {
            var mask = new bool[w * h];
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var v in poly)
            {
                minX = Mathf.Min(minX, v.x);
                minY = Mathf.Min(minY, v.y);
                maxX = Mathf.Max(maxX, v.x);
                maxY = Mathf.Max(maxY, v.y);
            }

            for (var y = Mathf.Max(0, (int)(minY - grow) - 1); y <= Mathf.Min(h - 1, (int)(maxY + grow) + 1); y++)
            for (var x = Mathf.Max(0, (int)(minX - grow) - 1); x <= Mathf.Min(w - 1, (int)(maxX + grow) + 1); x++)
                mask[y * w + x] = Inside(poly, x + 0.5f, y + 0.5f)
                                  || grow > 0 && EdgeDistance(poly, x + 0.5f, y + 0.5f) <= grow;
            return mask;
        }

        private static RectInt Bounds(int w, int h, bool[] mask, int padding)
        {
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (mask[y * w + x])
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }

            return new RectInt(minX - padding, minY - padding,
                maxX - minX + 1 + padding * 2, maxY - minY + 1 + padding * 2);
        }

        /// <summary>Cuts the masked pixels out of a picture.</summary>
        private static Pic Cut(Pic from, bool[] mask, RectInt area)
        {
            var cut = new Pic(area.width, area.height);
            for (var y = 0; y < area.height; y++)
            for (var x = 0; x < area.width; x++)
            {
                int sx = area.x + x, sy = area.y + y;
                if (sx < 0 || sy < 0 || sx >= from.w || sy >= from.h) continue;
                var c = from[sx, sy];
                cut[x, y] = mask[sy * from.w + sx] ? c : new Color32(c.r, c.g, c.b, 0);
            }
            return cut;
        }

        private static Rect ToRect(RectInt r) => new Rect(r.x, r.y, r.width, r.height);

        // ---------------------------------------------------------------- title

        private static void Title(Pic src, out string background, out string heart, out Rect heartArea,
            out string pull, out Rect pullArea, out string overlay, out Rect overlayArea)
        {
            var heartPoly = Poly(835, 357, 818, 338, 795, 315, 770, 302, 740, 296, 710, 296, 675, 302, 650, 317,
                627, 340, 614, 370, 609, 410, 614, 445, 627, 475, 650, 507, 685, 545, 725, 582, 770, 620, 810, 652,
                835, 671, 860, 654, 895, 625, 935, 590, 980, 547, 1010, 515, 1032, 485, 1047, 455, 1057, 425,
                1057, 395, 1047, 360, 1030, 335, 1005, 312, 975, 299, 940, 296, 910, 300, 885, 310, 860, 330, 842, 347);
            var pullPoly = Poly(810, 362, 820, 359, 852, 360, 862, 366, 859, 380, 852, 397, 850, 400, 849, 415,
                844, 424, 832, 425, 826, 420, 822, 412, 821, 400, 815, 390, 810, 372);
            var tailPoly = Poly(962, 270, 962, 287, 966, 300, 980, 309, 995, 314, 1015, 315, 1030, 309, 1042, 297,
                1055, 280, 1055, 270);

            int w = src.w, h = src.h;
            var heartMask = Mask(w, h, heartPoly, 4);
            var pullMask = Mask(w, h, pullPoly, 2);
            var tailMask = Mask(w, h, tailPoly, 0);

            // The letters of the game name, without the red heart or the screen behind them.
            var letters = new bool[w * h];
            for (var i = 0; i < letters.Length; i++)
            {
                if (!tailMask[i]) continue;
                var c = src.p[i];
                var red = c.r > 55 && c.r > c.g * 1.6f && c.r > c.b * 1.15f;
                var screen = c.r < 90 && c.g > 70 && c.g < 160 && c.b < 180;
                letters[i] = !red && !screen;
            }

            var body = new Pic(w, h);
            Array.Copy(src.p, body.p, src.p.Length);
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                if (!heartMask[i]) continue;

                if (pullMask[i])
                {
                    // Under the pull: the zipper track from lower down, red from beside it.
                    body[x, y] = x >= 821 && x <= 850 ? src[x, y + 75]
                        : x < 821 ? src[807, y] : src[866, y];
                }

                if (tailMask[i])
                {
                    var edge = EdgeDistance(heartPoly, x + 0.5f, y + 0.5f);
                    var inside = Inside(heartPoly, x + 0.5f, y + 0.5f);
                    body[x, y] = !inside || edge < 6f ? new Color32(78, 9, 30, 255) : src[985, 345];
                }
            }
            // Nothing may stick up out of the notch once the pull has moved down.
            for (var y = 0; y < 364; y++)
            for (var x = 806; x <= 866; x++)
            {
                if (!heartMask[y * w + x]) continue;
                if (!Inside(heartPoly, x + 0.5f, y + 0.5f)) body[x, y] = new Color32(78, 9, 30, 0);
                else if (pullMask[y * w + x])
                    body[x, y] = EdgeDistance(heartPoly, x + 0.5f, y + 0.5f) < 6f
                        ? new Color32(78, 9, 30, 255) : src[x, y + 75];
            }
            var heartBounds = Bounds(w, h, heartMask, 4);
            heart = Save(Cut(body, heartMask, heartBounds), "heart");
            heartArea = ToRect(heartBounds);

            var pullBounds = Bounds(w, h, pullMask, 3);
            pull = Save(Cut(src, pullMask, pullBounds), "zip_pull");
            pullArea = ToRect(pullBounds);

            var tailBounds = Bounds(w, h, letters, 3);
            overlay = Save(Cut(src, letters, tailBounds), "title_overlay");
            overlayArea = ToRect(tailBounds);

            // Paint the heart (and the shadow round it) out with the screen next to it.
            var hole = Mask(w, h, heartPoly, 9);
            var back = new Pic(w, h);
            Array.Copy(src.p, back.p, src.p.Length);
            // Row by row, fade from the screen colour left of the hole to the colour right of it.
            // That matches the edges exactly, which is all that ever shows when the heart tilts.
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (!hole[y * w + x]) continue;
                var end = x;
                while (end + 1 < w && hole[y * w + end + 1]) end++;
                // The top rows lie against the name banner, so they take the screen just below it.
                var row = Mathf.Max(y, 312);
                int from = x, to = end;
                while (hole[row * w + from]) from--;
                while (hole[row * w + to]) to++;
                var left = ScreenColour(src, from, row, -1);
                var right = ScreenColour(src, to, row, 1);
                for (var i = x; i <= end; i++)
                    if (!letters[y * w + i])
                        back[i, y] = Color.Lerp(left, right, (i - x + 0.5f) / (end - x + 1));
                x = end;
            }
            background = Save(back, "title_bg");
        }

        /// <summary>The monitor colour just outside the hole, stepping over the peach sparkles.</summary>
        private static Color ScreenColour(Pic src, int x, int y, int step)
        {
            var sum = Color.clear;
            var count = 0;
            for (var d = 2; d < 80 && count < 4; d++)
            {
                var c = src[Mathf.Clamp(x + d * step, 0, src.w - 1), y];
                if (c.r > 170) continue;
                sum += (Color)c;
                count++;
            }
            return count > 0 ? sum / count : (Color)src[x, y];
        }

        // ---------------------------------------------------------------- drawer

        private static readonly float[][] FolderShapes =
        {
            new float[] { 441,372, 443,360, 452,352, 462,350, 582,349, 588,328, 596,323, 686,323, 694,328, 700,349,
                1215,349, 1225,354, 1231,365, 1233,480, 441,480 },
            new float[] { 441,450, 444,438, 452,430, 462,428, 510,428, 516,418, 525,414, 775,413, 779,390, 788,384,
                882,383, 890,389, 896,413, 1215,420, 1227,428, 1233,445, 1236,560, 441,560 },
            new float[] { 430,530, 434,515, 445,508, 880,505, 884,478, 893,470, 992,469, 1000,477, 1006,505,
                1222,508, 1236,515, 1242,532, 1244,650, 430,650 },
            new float[] { 424,620, 428,603, 440,596, 598,596, 603,570, 612,567, 630,567, 638,575, 640,595, 972,594,
                978,565, 987,557, 1095,556, 1102,563, 1108,593, 1235,596, 1248,604, 1252,625, 1250,760, 424,760 }
        };

        private static readonly float[] FrontShape =
        {
            424,700, 1250,700, 1250,725, 1300,728, 1304,745, 1277,860, 1270,865, 405,865, 398,860, 371,745,
            372,728, 424,725
        };

        private static void Drawer(Pic src, out string[] folders, out Rect[] areas, out string front,
            out Rect frontArea)
        {
            int w = src.w, h = src.h;
            var shapes = new Vector2[FolderShapes.Length][];
            var masks = new bool[FolderShapes.Length][];
            for (var i = 0; i < shapes.Length; i++)
            {
                shapes[i] = Poly(FolderShapes[i]);
                masks[i] = Outlined(src, shapes[i]);
            }
            var frontMask = Outlined(src, Poly(FrontShape));

            folders = new string[shapes.Length];
            areas = new Rect[shapes.Length];
            for (var f = 0; f < shapes.Length; f++)
            {
                var hidden = new bool[w * h];
                var reds = new List<byte>();
                var greens = new List<byte>();
                var blues = new List<byte>();
                for (var i = 0; i < hidden.Length; i++)
                {
                    if (!masks[f][i]) continue;
                    hidden[i] = frontMask[i];
                    for (var g = f + 1; g < masks.Length && !hidden[i]; g++) hidden[i] = masks[g][i];
                    var c = src.p[i];
                    if (hidden[i] || c.r + c.g + c.b < 300) continue;
                    reds.Add(c.r);
                    greens.Add(c.g);
                    blues.Add(c.b);
                }
                reds.Sort();
                greens.Sort();
                blues.Sort();
                var flat = new Color32(reds[reds.Count / 2], greens[greens.Count / 2], blues[blues.Count / 2], 255);

                var painted = new Pic(w, h);
                Array.Copy(src.p, painted.p, src.p.Length);
                for (var x = 0; x < w; x++)
                {
                    // The hidden part carries on in the colour last seen above it in this column,
                    // so cards run on behind the next folder and there is no visible step.
                    var carry = flat;
                    for (var y = 0; y < h; y++)
                    {
                        var i = y * w + x;
                        if (!hidden[i])
                        {
                            if (y >= 4 && masks[f][i])
                            {
                                var above = src[x, y - 4];
                                carry = masks[f][i - 4 * w] && above.r + above.g + above.b > 360 ? above : carry;
                            }
                            continue;
                        }
                        // Keep a dark line down the sides of the part that was hidden.
                        var side = SideDistance(shapes[f], x + 0.5f, y + 0.5f);
                        painted[x, y] = side < 5f ? new Color32(62, 22, 70, 255) : carry;
                    }
                }

                var bounds = Bounds(w, h, masks[f], 10);
                folders[f] = Save(Cut(painted, masks[f], bounds), "folder_" + Colours[f]);
                areas[f] = ToRect(bounds);
            }

            var frontBounds = Bounds(w, h, frontMask, 3);
            front = Save(Cut(src, frontMask, frontBounds), "drawer_front");
            frontArea = ToRect(frontBounds);
        }

        /// <summary>
        /// The polygon plus the dark outline drawn just outside it, and nothing else from outside.
        /// So a moved piece takes its own outline with it and leaves no rim of what was behind.
        /// </summary>
        private static bool[] Outlined(Pic src, Vector2[] poly)
        {
            int w = src.w, h = src.h;
            var mask = Mask(w, h, poly, 0.5f);
            var wide = Mask(w, h, poly, 5.5f);
            var dark = new bool[w * h];
            for (var i = 0; i < dark.Length; i++)
                dark[i] = wide[i] && !mask[i] && src.p[i].r + src.p[i].g + src.p[i].b < 260;

            var result = (bool[])mask.Clone();
            for (var y = 1; y < h - 1; y++)
            for (var x = 1; x < w - 1; x++)
            {
                var i = y * w + x;
                if (wide[i] && (dark[i] || dark[i - 1] || dark[i + 1] || dark[i - w] || dark[i + w])) result[i] = true;
            }
            return result;
        }

        /// <summary>Distance to the nearest upright-ish edge, so the flat bottom gets no line.</summary>
        private static float SideDistance(Vector2[] poly, float x, float y)
        {
            var best = float.MaxValue;
            var p = new Vector2(x, y);
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if (Mathf.Abs(poly[i].y - poly[j].y) > Mathf.Abs(poly[i].x - poly[j].x) * 3f)
                    best = Mathf.Min(best, SegmentDistance(p, poly[j], poly[i]));
            return best;
        }

        // ---------------------------------------------------------------- folder in hand

        private static readonly Color32 TileColour = new Color32(135, 77, 173, 255);
        private static readonly Color32 GridColour = new Color32(56, 38, 107, 255);

        /// <summary>True for the tile, the grid and the soft pixels between them.</summary>
        private static bool Backdrop(Color32 c)
        {
            var grid = new Vector3(GridColour.r, GridColour.g, GridColour.b);
            var line = new Vector3(TileColour.r, TileColour.g, TileColour.b) - grid;
            var at = new Vector3(c.r, c.g, c.b) - grid;
            var t = Mathf.Clamp01(Vector3.Dot(at, line) / line.sqrMagnitude);
            return (at - line * t).magnitude < 30f;
        }

        private static string Hand(string colour)
        {
            var pic = Pic.Load($"hand_{colour}.png");
            int w = pic.w, h = pic.h;
            var gone = new bool[w * h];
            var queue = new Queue<int>();

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                var i = y * w + x;
                if (gone[i] || !Backdrop(pic.p[i])) return;
                gone[i] = true;
                queue.Enqueue(i);
            }

            for (var x = 0; x < w; x++)
            {
                Visit(x, 0);
                Visit(x, h - 1);
            }
            for (var y = 0; y < h; y++)
            {
                Visit(0, y);
                Visit(w - 1, y);
            }
            while (queue.Count > 0)
            {
                var i = queue.Dequeue();
                int x = i % w, y = i / w;
                Visit(x + 1, y);
                Visit(x - 1, y);
                Visit(x, y + 1);
                Visit(x, y - 1);
            }

            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                var c = pic.p[i];
                if (gone[i])
                {
                    pic.p[i] = new Color32(12, 4, 15, 0);
                    continue;
                }
                var edge = x > 0 && gone[i - 1] || x < w - 1 && gone[i + 1]
                           || y > 0 && gone[i - w] || y < h - 1 && gone[i + w];
                if (edge) pic.p[i] = new Color32((byte)(c.r / 2), (byte)(c.g / 2), (byte)(c.b / 2), 190);
            }
            return Save(pic, "hand_" + colour);
        }

        private static string Tile()
        {
            var pic = new Pic(1672, 941);
            const float cellW = 180f, cellH = 160f, firstX = 130f, firstY = 98f, half = 3f;
            for (var y = 0; y < pic.h; y++)
            for (var x = 0; x < pic.w; x++)
            {
                var dx = Mathf.Abs(Mathf.Repeat(x - firstX + cellW / 2f, cellW) - cellW / 2f);
                var dy = Mathf.Abs(Mathf.Repeat(y - firstY + cellH / 2f, cellH) - cellH / 2f);
                var line = Mathf.Clamp01(half + 0.5f - Mathf.Min(dx, dy));
                pic[x, y] = Color32.Lerp(TileColour, GridColour, line);
            }
            return Save(pic, "tile");
        }

        // ---------------------------------------------------------------- surgery

        private static string Organ(Pic src, string name, float cx, float cy, float rx, float ry, float degrees,
            out Rect area)
        {
            var angle = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            var reach = Mathf.CeilToInt(Mathf.Max(rx, ry)) + 3;
            var bounds = new RectInt((int)cx - reach, (int)cy - reach, reach * 2, reach * 2);
            var cut = new Pic(bounds.width, bounds.height);
            for (var y = 0; y < bounds.height; y++)
            for (var x = 0; x < bounds.width; x++)
            {
                var c = src[bounds.x + x, bounds.y + y];
                var dx = bounds.x + x + 0.5f - cx;
                var up = cy - (bounds.y + y + 0.5f);
                var u = dx * cos + up * sin;
                var v = -dx * sin + up * cos;
                var q = Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry));
                var alpha = Mathf.Clamp01((1f - q) * Mathf.Min(rx, ry) / 3f);
                // The pale ribs lie in front of the organs and must not move with them.
                if (c.g > 185 && c.r > 225) alpha = 0f;
                cut[x, y] = new Color32(c.r, c.g, c.b, (byte)(alpha * 255f));
            }
            area = ToRect(bounds);
            return Save(cut, name);
        }

        // ---------------------------------------------------------------- arm

        private struct Frame
        {
            public string path;
            public Vector2 tip;
        }

        private static Frame[] Arm(out string sleevePath)
        {
            var sheet = Pic.Load("arm_sheet.png");
            int w = sheet.w, h = sheet.h;
            var label = new int[w * h];
            var parts = new List<List<int>>();
            var stack = new Stack<int>();
            for (var start = 0; start < label.Length; start++)
            {
                if (label[start] != 0 || sheet.p[start].a < 128) continue;
                var part = new List<int>();
                label[start] = parts.Count + 1;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    var i = stack.Pop();
                    part.Add(i);
                    int x = i % w, y = i / w;
                    for (var oy = -1; oy <= 1; oy++)
                    for (var ox = -1; ox <= 1; ox++)
                    {
                        int nx = x + ox, ny = y + oy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        var n = ny * w + nx;
                        if (label[n] != 0 || sheet.p[n].a < 128) continue;
                        label[n] = label[start];
                        stack.Push(n);
                    }
                }
                parts.Add(part);
            }

            var arms = parts.FindAll(part => part.Count > 2000);
            if (arms.Count != 30) throw new InvalidOperationException($"Expected 30 arms, found {arms.Count}.");

            float CentreY(List<int> part)
            {
                long sum = 0;
                foreach (var i in part) sum += i / w;
                return (float)sum / part.Count;
            }

            float CentreX(List<int> part)
            {
                long sum = 0;
                foreach (var i in part) sum += i % w;
                return (float)sum / part.Count;
            }

            arms.Sort((a, b) => CentreY(a).CompareTo(CentreY(b)));
            for (var row = 0; row < 3; row++)
                arms.Sort(row * 10, 10, Comparer<List<int>>.Create((a, b) => CentreX(a).CompareTo(CentreX(b))));

            var frames = new Frame[30];
            sleevePath = null;
            for (var f = 0; f < 30; f++)
            {
                var mask = new bool[w * h];
                foreach (var i in arms[f]) mask[i] = true;
                var tight = Bounds(w, h, mask, 0);

                // Keep the soft pixels right next to the solid shape, and none of the glow.
                var soft = (bool[])mask.Clone();
                foreach (var i in arms[f])
                    foreach (var n in new[] { i - 1, i + 1, i - w, i + w })
                        if (n >= 0 && n < soft.Length && sheet.p[n].a > 60) soft[n] = true;

                var bounds = new RectInt(tight.x - 3, tight.y - 3, tight.width + 6, tight.height + 6);
                var cut = Cut(sheet, soft, bounds);
                for (var i = 0; i < cut.p.Length; i++)
                    if (cut.p[i].a >= 240) cut.p[i].a = 255;

                var bottom = tight.yMax - 1;
                int left = w, right = 0;
                foreach (var i in arms[f])
                {
                    if (i / w < bottom - 5) continue;
                    left = Mathf.Min(left, i % w);
                    right = Mathf.Max(right, i % w);
                }
                var pivotX = (left + right + 1) * 0.5f;
                float pivotY = tight.yMax;

                double tipSum = 0;
                var tipCount = 0;
                foreach (var i in arms[f])
                {
                    if (i / w > tight.y + 22) continue;
                    tipSum += i % w + 0.5;
                    tipCount++;
                }
                var tipX = (float)(tipSum / tipCount);
                var tipY = tight.y + 14f;

                var pivot = new Vector2((pivotX - bounds.x) / bounds.width, (bounds.yMax - pivotY) / bounds.height);
                frames[f] = new Frame
                {
                    path = Save(cut, $"arm_{f:00}", pivot),
                    tip = new Vector2(tipX - pivotX, pivotY - tipY)
                };

                if (f != 29) continue;
                var strip = new RectInt(left - 2, bottom - 11, right - left + 5, 8);
                sleevePath = Save(Cut(sheet, mask, strip), "sleeve");
            }
            return frames;
        }

        // ---------------------------------------------------------------- tool icons

        private static readonly Color32 Line = new Color32(30, 14, 40, 255);
        private static readonly Color32 Steel = new Color32(226, 219, 240, 255);
        private static readonly Color32 SteelDark = new Color32(176, 163, 205, 255);
        private static readonly Color32 Pink = new Color32(243, 98, 150, 255);
        private static readonly Color32 Teal = new Color32(96, 201, 198, 255);
        private static readonly Color32 Gold = new Color32(251, 196, 72, 255);

        /// <summary>Paints one shape with its outline. distance is negative inside the shape.</summary>
        private static void Paint(Pic pic, Func<Vector2, float> distance, Color32 fill, float outline = 7f)
        {
            for (var y = 0; y < pic.h; y++)
            for (var x = 0; x < pic.w; x++)
            {
                var d = distance(new Vector2(x + 0.5f, y + 0.5f));
                if (d > outline + 1f) continue;
                Over(pic, x, y, Line, Mathf.Clamp01(outline + 0.5f - d));
                Over(pic, x, y, fill, Mathf.Clamp01(0.5f - d));
            }
        }

        private static void Over(Pic pic, int x, int y, Color32 colour, float alpha)
        {
            if (alpha <= 0f) return;
            Color under = pic[x, y];
            var outAlpha = alpha + under.a * (1f - alpha);
            var mixed = ((Color)colour * alpha + under * under.a * (1f - alpha)) / outAlpha;
            mixed.a = outAlpha;
            pic[x, y] = mixed;
        }

        private static Func<Vector2, float> Bar(float ax, float ay, float bx, float by, float radius) =>
            p => SegmentDistance(p, new Vector2(ax, ay), new Vector2(bx, by)) - radius;

        private static Func<Vector2, float> Disc(float x, float y, float radius) =>
            p => Vector2.Distance(p, new Vector2(x, y)) - radius;

        private static Func<Vector2, float> Hoop(float x, float y, float radius, float thickness) =>
            p => Mathf.Abs(Vector2.Distance(p, new Vector2(x, y)) - radius) - thickness;

        private static Func<Vector2, float> Shape(params float[] xy)
        {
            var poly = Poly(xy);
            return p => Inside(poly, p.x, p.y) ? -EdgeDistance(poly, p.x, p.y) : EdgeDistance(poly, p.x, p.y);
        }

        private static string Icon(string name, Action<Pic> draw)
        {
            var pic = new Pic(256, 256);
            for (var i = 0; i < pic.p.Length; i++) pic.p[i] = new Color32(30, 14, 40, 0);
            draw(pic);
            return Save(pic, "icon_" + name);
        }

        private static Dictionary<string, string> Icons() => new Dictionary<string, string>
        {
            ["Forceps"] = Icon("forceps", pic =>
            {
                Paint(pic, Bar(118, 222, 82, 74, 11), Steel);
                Paint(pic, Bar(82, 74, 110, 28, 8), Steel);
                Paint(pic, Bar(138, 222, 174, 74, 11), Steel);
                Paint(pic, Bar(174, 74, 146, 28, 8), Steel);
                Paint(pic, Bar(116, 224, 140, 224, 17), SteelDark);
                Paint(pic, Bar(100, 140, 108, 172, 7), Pink, 5f);
                Paint(pic, Bar(156, 140, 148, 172, 7), Pink, 5f);
            }),
            ["Scissors"] = Icon("scissors", pic =>
            {
                Paint(pic, Bar(100, 166, 90, 186, 9), Steel);
                Paint(pic, Bar(156, 166, 166, 186, 9), Steel);
                Paint(pic, Hoop(78, 206, 28, 9), Pink);
                Paint(pic, Hoop(178, 206, 28, 9), Pink);
                Paint(pic, Shape(150, 22, 172, 24, 112, 166, 92, 160), Steel);
                Paint(pic, Shape(106, 22, 84, 24, 144, 166, 164, 160), SteelDark);
                Paint(pic, Disc(128, 112, 10), Gold, 5f);
            }),
            ["Hemostat"] = Icon("hemostat", pic =>
            {
                Paint(pic, Bar(118, 110, 116, 56, 7), Steel);
                Paint(pic, Bar(116, 56, 134, 24, 7), Steel);
                Paint(pic, Bar(138, 110, 136, 62, 7), Steel);
                Paint(pic, Bar(136, 62, 150, 36, 7), Steel);
                Paint(pic, Bar(118, 110, 164, 188, 9), SteelDark);
                Paint(pic, Bar(138, 110, 92, 188, 9), Steel);
                Paint(pic, Bar(110, 160, 146, 160, 6), Steel, 5f);
                Paint(pic, Hoop(80, 208, 24, 8), Gold);
                Paint(pic, Hoop(176, 208, 24, 8), Gold);
                Paint(pic, Disc(128, 126, 10), Pink, 5f);
            }),
            ["SuctionTip"] = Icon("suction_tip", pic =>
            {
                var hose = new[]
                {
                    new Vector2(172, 150), new Vector2(204, 178), new Vector2(208, 210), new Vector2(180, 230),
                    new Vector2(140, 226), new Vector2(104, 206), new Vector2(68, 208), new Vector2(38, 232)
                };
                Paint(pic, p =>
                {
                    var best = float.MaxValue;
                    for (var i = 1; i < hose.Length; i++)
                        best = Mathf.Min(best, SegmentDistance(p, hose[i - 1], hose[i]));
                    return best - 11f;
                }, Teal);
                Paint(pic, Bar(46, 34, 130, 112, 11), Steel);
                Paint(pic, Bar(30, 34, 50, 22, 8), SteelDark);
                Paint(pic, Bar(132, 114, 174, 152, 23), Pink);
                Paint(pic, Bar(140, 106, 122, 126, 7), Gold, 5f);
                Paint(pic, Bar(156, 124, 166, 133, 4), Steel, 4f);
            }),
            ["BoneSaw"] = Icon("bone_saw", pic =>
            {
                var teeth = new List<float> { 88, 122, 196, 26, 226, 34, 236, 62 };
                var from = new Vector2(236, 62);
                var to = new Vector2(128, 162);
                var outward = new Vector2(to.y - from.y, from.x - to.x).normalized;
                const int count = 8;
                for (var i = 0; i < count; i++)
                {
                    var a = Vector2.Lerp(from, to, (i + 0.5f) / count) + outward * 15f;
                    var b = Vector2.Lerp(from, to, (i + 1f) / count);
                    teeth.Add(a.x);
                    teeth.Add(a.y);
                    teeth.Add(b.x);
                    teeth.Add(b.y);
                }
                Paint(pic, Shape(teeth.ToArray()), Steel);
                Paint(pic, Bar(108, 126, 196, 46, 3), SteelDark, 0f);
                Paint(pic, Bar(108, 146, 50, 204, 25), Pink);
                Paint(pic, Disc(96, 158, 8), Gold, 5f);
                Paint(pic, Disc(62, 192, 8), Gold, 5f);
            })
        };

        // ---------------------------------------------------------------- import

        private static void Import()
        {
            AssetDatabase.Refresh();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var file in saved)
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(file.path);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.maxTextureSize = 2048;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = file.pivot;
                    importer.SetTextureSettings(settings);
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("No sprite at " + path);
            return sprite;
        }

        [MenuItem("Potter/Build Art")]
        public static void Build()
        {
            saved.Clear();
            Directory.CreateDirectory(Output);

            Title(Pic.Load("title.png"), out var titleBg, out var heart, out var heartArea, out var pull,
                out var pullArea, out var overlay, out var overlayArea);
            Drawer(Pic.Load("drawer.png"), out var folders, out var folderAreas, out var front, out var frontArea);
            var drawerBg = Save(Pic.Load("drawer.png"), "drawer_bg");

            var hands = new string[Colours.Length];
            for (var i = 0; i < Colours.Length; i++) hands[i] = Hand(Colours[i]);
            var tile = Tile();

            var surgery = Pic.Load("surgery.png");
            var surgeryBg = Save(surgery, "surgery_bg");
            var lungs = new string[3];
            var lungAreas = new Rect[3];
            lungs[0] = Organ(surgery, "lung_upper_left", 732, 437, 66, 41, 22, out lungAreas[0]);
            lungs[1] = Organ(surgery, "lung_upper_right", 941, 427, 55, 40, 0, out lungAreas[1]);
            lungs[2] = Organ(surgery, "lung_lower_left", 745, 670, 71, 49, 28, out lungAreas[2]);
            var organ = Organ(surgery, "heart_organ", 953, 662, 76, 60, 25, out var organArea);

            var frames = Arm(out var sleeve);
            var icons = Icons();

            Import();

            Directory.CreateDirectory(Path.GetDirectoryName(ArtPath));
            var art = AssetDatabase.LoadAssetAtPath<GameArtSO>(ArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<GameArtSO>();
                AssetDatabase.CreateAsset(art, ArtPath);
            }

            art.titleBackground = Load(titleBg);
            art.heart = new ArtPiece { sprite = Load(heart), area = heartArea };
            art.zipPull = new ArtPiece { sprite = Load(pull), area = pullArea };
            art.titleOverlay = new ArtPiece { sprite = Load(overlay), area = overlayArea };
            art.drawerBackground = Load(drawerBg);
            art.folders = new ArtPiece[folders.Length];
            for (var i = 0; i < folders.Length; i++)
                art.folders[i] = new ArtPiece { sprite = Load(folders[i]), area = folderAreas[i] };
            art.drawerFront = new ArtPiece { sprite = Load(front), area = frontArea };
            art.tileBackground = Load(tile);
            art.hands = Array.ConvertAll(hands, Load);
            art.surgeryBackground = Load(surgeryBg);
            art.heartOrgan = new ArtPiece { sprite = Load(organ), area = organArea };
            art.lungs = new ArtPiece[lungs.Length];
            for (var i = 0; i < lungs.Length; i++)
                art.lungs[i] = new ArtPiece { sprite = Load(lungs[i]), area = lungAreas[i] };
            art.armFrames = new ArmFrame[frames.Length];
            for (var i = 0; i < frames.Length; i++)
                art.armFrames[i] = new ArmFrame { sprite = Load(frames[i].path), tip = frames[i].tip };
            art.sleeve = Load(sleeve);
            EditorUtility.SetDirty(art);

            foreach (var icon in icons)
            {
                var tool = AssetDatabase.LoadAssetAtPath<ToolSO>($"{Root}/Resources/Tools/Tool_{icon.Key}.asset");
                if (tool == null)
                {
                    Debug.LogWarning($"[Potter] No tool asset for icon {icon.Key}.");
                    continue;
                }
                tool.icon = Load(icon.Value);
                EditorUtility.SetDirty(tool);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Potter] Art built: {saved.Count} sprites.");
        }
    }
}
