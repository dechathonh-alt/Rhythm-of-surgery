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

            /// <summary>
            /// Some pictures came a pixel or two narrower. The edge is repeated to fill the gap;
            /// nothing is resized, so nothing is stretched.
            /// </summary>
            public Pic Widened(int width)
            {
                if (w >= width) return this;
                var wide = new Pic(width, h);
                for (var y = 0; y < h; y++)
                for (var x = 0; x < width; x++)
                    wide[x, y] = this[Mathf.Min(x, w - 1), y];
                return wide;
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

        /// <summary>The three title buttons: the white power sign, the gear and the speaker.</summary>
        private static void TitleButtons(Pic src, ArtPiece[] pieces, string[] paths)
        {
            int w = src.w, h = src.h;
            var gear = Poly(1337,134, 1340,128, 1360,128, 1364,134, 1364,140, 1374,138, 1379,134, 1386,136, 1391,143,
                1391,149, 1385,155, 1386,160, 1395,161, 1399,165, 1399,180, 1395,187, 1386,188, 1384,194, 1390,198,
                1391,204, 1384,212, 1379,214, 1373,209, 1367,211, 1366,217, 1361,219, 1342,219, 1338,214, 1338,208,
                1330,206, 1324,211, 1319,211, 1312,203, 1312,198, 1317,193, 1314,187, 1308,186, 1304,181, 1304,166,
                1308,161, 1317,160, 1318,155, 1311,150, 1311,145, 1318,136, 1325,134, 1330,139, 1337,140);
            var speaker = Poly(1314,258, 1317,254, 1335,253, 1356,235, 1362,233, 1368,236, 1372,248, 1378,246,
                1383,238, 1388,238, 1394,243, 1400,254, 1404,268, 1402,284, 1396,294, 1388,300, 1382,300, 1378,295,
                1373,290, 1368,301, 1363,305, 1357,304, 1336,289, 1318,288, 1314,284);

            // The sign is whatever is near white on the red button.
            var sign = new RectInt(812, 708, 46, 51);
            var icon = new Pic(sign.width, sign.height);
            for (var y = 0; y < sign.height; y++)
            for (var x = 0; x < sign.width; x++)
            {
                var c = src[sign.x + x, sign.y + y];
                var white = Mathf.Clamp01((c.g - 70) / 150f);
                icon[x, y] = new Color32(255, 248, 246, (byte)(white * 255f));
            }
            paths[0] = Save(icon, "power_icon");
            pieces[0].area = ToRect(sign);

            var shapes = new[] { gear, speaker };
            var names = new[] { "gear_icon", "speaker_icon" };
            for (var i = 0; i < shapes.Length; i++)
            {
                var mask = Mask(w, h, shapes[i], 1f);
                var bounds = Bounds(w, h, mask, 4);
                paths[i + 1] = Save(Cut(src, mask, bounds), names[i]);
                pieces[i + 1].area = ToRect(bounds);
            }
        }

        // ---------------------------------------------------------------- drawer

        private static readonly float[] FrontShape =
        {
            424,700, 1250,700, 1250,725, 1300,728, 1304,745, 1277,860, 1270,865, 405,865, 398,860, 371,745,
            372,728, 424,725
        };

        /// <summary>
        /// The drawer front comes from the closed picture. Each lifted folder, and the folders
        /// pushed down in front of it, come from that folder's own picture.
        /// </summary>
        private static void Drawer(Pic rest, out string[] folders, out Rect[] areas, out string[] befores,
            out Rect[] beforeAreas, out string front, out Rect frontArea)
        {
            int w = rest.w, h = rest.h;
            folders = new string[Colours.Length];
            areas = new Rect[Colours.Length];
            befores = new string[Colours.Length];
            beforeAreas = new Rect[Colours.Length];
            for (var f = 0; f < Colours.Length; f++)
            {
                var picture = Pic.Load($"drawer_{Colours[f]}.png").Widened(w);
                var mask = Outlined(picture, DrawerShapes.Raised[f]);
                var bounds = Bounds(w, h, mask, 10);
                folders[f] = Save(Cut(picture, mask, bounds), "folder_" + Colours[f]);
                areas[f] = ToRect(bounds);

                if (f >= DrawerShapes.Front.Length) continue;
                var beforeMask = Outlined(picture, DrawerShapes.Front[f]);
                var beforeBounds = Bounds(w, h, beforeMask, 3);
                befores[f] = Save(Cut(picture, beforeMask, beforeBounds), "before_" + Colours[f]);
                beforeAreas[f] = ToRect(beforeBounds);
            }

            var frontMask = Outlined(rest, Poly(FrontShape));
            var frontBounds = Bounds(w, h, frontMask, 3);
            front = Save(Cut(rest, frontMask, frontBounds), "drawer_front");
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

        // ---------------------------------------------------------------- surgery hands

        private struct Frame
        {
            public string path;
            public Vector2 tip;
        }

        /// <summary>Frames of the sheet, counted row by row: the open palm and the pinch.</summary>
        private const int OpenArm = 20, PinchArm = 15;

        /// <summary>
        /// The sheet has 3 rows of 10 right arms. The game uses a 2 x 2 set made from it:
        /// row 0 open, row 1 pinch; column 0 the mirrored left arm, column 1 the right arm.
        /// </summary>
        private static Frame[] Hands(out string sleevePath)
        {
            var sheet = Pic.Load("hand_sheet.png");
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

            var frames = new Frame[4];
            sleevePath = null;
            var chosen = new[] { OpenArm, PinchArm };
            var names = new[] { "open", "pinch" };
            for (var row = 0; row < 2; row++)
            {
                var arm = arms[chosen[row]];
                var mask = new bool[w * h];
                foreach (var i in arm) mask[i] = true;
                var tight = Bounds(w, h, mask, 0);

                // Keep the soft pixels right next to the solid shape, and none of the glow.
                var soft = (bool[])mask.Clone();
                foreach (var i in arm)
                    foreach (var n in new[] { i - 1, i + 1, i - w, i + w })
                        if (n >= 0 && n < soft.Length && sheet.p[n].a > 60) soft[n] = true;

                var bounds = new RectInt(tight.x - 3, tight.y - 3, tight.width + 6, tight.height + 6);
                var cut = Cut(sheet, soft, bounds);
                for (var i = 0; i < cut.p.Length; i++)
                {
                    if (cut.p[i].a >= 240) cut.p[i].a = 255;
                    else if (!soft[(bounds.y + i / cut.w) * w + bounds.x + i % cut.w]) cut.p[i].a = 0;
                }

                var bottom = tight.yMax - 1;
                int left = w, right = 0;
                foreach (var i in arm)
                {
                    if (i / w < bottom - 5) continue;
                    left = Mathf.Min(left, i % w);
                    right = Mathf.Max(right, i % w);
                }
                var pivotX = (left + right + 1) * 0.5f;
                float pivotY = tight.yMax;

                double tipSum = 0;
                var tipCount = 0;
                foreach (var i in arm)
                {
                    if (i / w > tight.y + 22) continue;
                    tipSum += i % w + 0.5;
                    tipCount++;
                }
                var tipX = (float)(tipSum / tipCount) - pivotX;
                var tipY = pivotY - (tight.y + 14f);

                var pivot = new Vector2((pivotX - bounds.x) / bounds.width, (bounds.yMax - pivotY) / bounds.height);
                var mirrored = new Pic(cut.w, cut.h);
                for (var y = 0; y < cut.h; y++)
                for (var x = 0; x < cut.w; x++)
                    mirrored[x, y] = cut[cut.w - 1 - x, y];

                frames[row * 2] = new Frame
                {
                    path = Save(mirrored, $"hand_{names[row]}_left", new Vector2(1f - pivot.x, pivot.y)),
                    tip = new Vector2(-tipX, tipY)
                };
                frames[row * 2 + 1] = new Frame
                {
                    path = Save(cut, $"hand_{names[row]}_right", pivot),
                    tip = new Vector2(tipX, tipY)
                };

                if (row != 0) continue;
                var strip = new RectInt(left - 2, bottom - 11, right - left + 5, 8);
                sleevePath = Save(Cut(sheet, mask, strip), "sleeve");
            }
            return frames;
        }

        // ---------------------------------------------------------------- patient portraits

        /// <summary>Which face on the sheet each case uses, left to right. Change these to swap patients.</summary>
        private static readonly (string caseId, int face)[] Patients =
        {
            ("Case_Appendix", 0), ("Case_Cardiac", 1), ("CASE-001", 2), ("Case_Spleen", 3)
        };

        private const int Faces = 4;

        /// <summary>One eye on a face card: its pupil and its heavy lid, in card pixels from the top left.</summary>
        private struct Eye
        {
            public float x, y, rx, ry, lidX, lidY, lidEndX, lidEndY;

            public Eye(float x, float y, float rx, float ry, float lidX, float lidY, float lidEndX, float lidEndY)
            {
                this.x = x;
                this.y = y;
                this.rx = rx;
                this.ry = ry;
                this.lidX = lidX;
                this.lidY = lidY;
                this.lidEndX = lidEndX;
                this.lidEndY = lidEndY;
            }
        }

        /// <summary>Left and right eye of each face.</summary>
        private static readonly Eye[][] Eyes =
        {
            new[] { new Eye(229, 374, 22, 23, 184, 357, 254, 350), new Eye(344, 372, 20, 22, 317, 349, 383, 354) },
            new[] { new Eye(218, 393, 21, 19, 176, 372, 245, 368), new Eye(338, 391, 20, 19, 307, 369, 370, 374) },
            new[] { new Eye(225, 377, 20, 21, 172, 358, 243, 352), new Eye(343, 372, 19, 20, 313, 352, 384, 357) },
            new[] { new Eye(229, 374, 19, 20, 176, 356, 248, 350), new Eye(345, 370, 19, 20, 318, 348, 383, 354) }
        };

        /// <summary>One face card cut from the sheet, with the black round its corners cleared.</summary>
        private static Pic FaceCard(Pic sheet, int face)
        {
            var width = sheet.w / Faces;
            var card = new Pic(width, sheet.h);
            for (var y = 0; y < card.h; y++)
            for (var x = 0; x < width; x++)
                card[x, y] = sheet[face * width + x, y];

            var todo = new Stack<int>();
            var seen = new bool[width * card.h];
            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= width || y >= card.h || seen[y * width + x]) return;
                seen[y * width + x] = true;
                var c = card[x, y];
                if (Mathf.Max(c.r, c.g, c.b) < 14) todo.Push(y * width + x);
            }
            for (var x = 0; x < width; x++)
            {
                Visit(x, 0);
                Visit(x, card.h - 1);
            }
            for (var y = 0; y < card.h; y++)
            {
                Visit(0, y);
                Visit(width - 1, y);
            }
            while (todo.Count > 0)
            {
                var at = todo.Pop();
                int x = at % width, y = at / width;
                card.p[at] = new Color32(0, 0, 0, 0);
                Visit(x - 1, y);
                Visit(x + 1, y);
                Visit(x, y - 1);
                Visit(x, y + 1);
            }
            return card;
        }

        /// <summary>Paints a shape with no outline.</summary>
        private static void Fill(Pic pic, Func<Vector2, float> distance, Color32 colour)
        {
            for (var y = 0; y < pic.h; y++)
            for (var x = 0; x < pic.w; x++)
                if (pic[x, y].a > 0)
                    Over(pic, x, y, colour, Mathf.Clamp01(0.5f - distance(new Vector2(x + 0.5f, y + 0.5f))));
        }

        /// <summary>The calm face is the sheet's own. In pain the eyes screw shut and the card turns red.</summary>
        private static string Portrait(Pic sheet, string caseId, int face, bool pain)
        {
            var pic = FaceCard(sheet, face);
            if (pain)
            {
                // Skin from the nose bridge, between the eyes and under any hair.
                var eyes = Eyes[face];
                var skin = pic[(int)eyes[0].x + 40, (int)eyes[0].y + 22];
                foreach (var eye in eyes)
                {
                    var e = eye;
                    Fill(pic, p => (new Vector2((p.x - e.x) / (e.rx + 4f), (p.y - e.y) / (e.ry + 4f)).magnitude - 1f)
                                   * Mathf.Min(e.rx, e.ry), skin);
                    Fill(pic, Bar(e.lidX, e.lidY, e.lidEndX, e.lidEndY, 11f), skin);
                }
                for (var side = 0; side < 2; side++)
                {
                    var e = eyes[side];
                    var outer = side == 0 ? -1f : 1f;
                    Fill(pic, Bar(e.x + 24f * outer, e.y - 20f, e.x - 18f * outer, e.y, 7f), Line);
                    Fill(pic, Bar(e.x - 18f * outer, e.y, e.x + 24f * outer, e.y + 18f, 7f), Line);
                }
                Paint(pic, Disc(eyes[1].x + 78f, eyes[1].y - 62f, 15f), new Color32(150, 220, 250, 255), 6f);
                var red = new Color32(214, 44, 60, 255);
                for (var i = 0; i < pic.p.Length; i++)
                {
                    var c = pic.p[i];
                    if (c.a == 0) continue;
                    Color32 mixed = Color32.Lerp(c, red, 0.28f);
                    mixed.a = c.a;
                    pic.p[i] = mixed;
                }
            }
            return Save(pic, $"portrait_{caseId}_{(pain ? "pain" : "calm")}");
        }

        // ---------------------------------------------------------------- intro comic

        /// <summary>One speech bubble: a point inside it, and any part of it that is not cream.</summary>
        private struct Bubble
        {
            public int x, y;
            public Vector2[] extra;
        }

        private static Bubble At(int x, int y, Vector2[] extra = null) => new Bubble { x = x, y = y, extra = extra };

        /// <summary>The bubbles of each page, in reading order.</summary>
        private static readonly Bubble[][] ComicBubbles =
        {
            new[] { At(1270, 545) },
            new[]
            {
                At(200, 265, Poly(64, 46, 96, 32, 122, 38, 134, 62, 188, 96, 182, 146, 138, 156, 96, 122, 64, 84)),
                At(1500, 350), At(95, 700), At(1420, 765)
            },
            new[] { At(1200, 865) }
        };

        private const int BubbleEdge = 11;

        private static bool Cream(Color32 c) => c.r > 222 && c.g > 212 && c.b > 196;

        /// <summary>The bubble round a point: the cream area, the words in it and its dark outline.</summary>
        private static bool[] BubbleMask(Pic page, Bubble bubble)
        {
            int w = page.w, h = page.h;
            if (!Cream(page[bubble.x, bubble.y]))
                throw new InvalidOperationException($"No bubble at {bubble.x},{bubble.y}: {page[bubble.x, bubble.y]}");

            var inside = new bool[w * h];
            var todo = new Stack<int>();
            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h || inside[y * w + x] || !Cream(page[x, y])) return;
                inside[y * w + x] = true;
                todo.Push(y * w + x);
            }
            Visit(bubble.x, bubble.y);
            while (todo.Count > 0)
            {
                var at = todo.Pop();
                int x = at % w, y = at / w;
                Visit(x - 1, y);
                Visit(x + 1, y);
                Visit(x, y - 1);
                Visit(x, y + 1);
            }
            if (bubble.extra != null)
            {
                var extra = Mask(w, h, bubble.extra, 0);
                for (var i = 0; i < inside.Length; i++) inside[i] |= extra[i];
            }

            // The words are holes in the cream: whatever cannot be reached from outside is inside.
            var outside = new bool[w * h];
            void Spread(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h || outside[y * w + x] || inside[y * w + x]) return;
                outside[y * w + x] = true;
                todo.Push(y * w + x);
            }
            for (var x = 0; x < w; x++)
            {
                Spread(x, 0);
                Spread(x, h - 1);
            }
            for (var y = 0; y < h; y++)
            {
                Spread(0, y);
                Spread(w - 1, y);
            }
            while (todo.Count > 0)
            {
                var at = todo.Pop();
                int x = at % w, y = at / w;
                Spread(x - 1, y);
                Spread(x + 1, y);
                Spread(x, y - 1);
                Spread(x, y + 1);
            }

            var mask = new bool[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (outside[y * w + x]) continue;
                for (var dy = -BubbleEdge; dy <= BubbleEdge; dy++)
                for (var dx = -BubbleEdge; dx <= BubbleEdge; dx++)
                {
                    int px = x + dx, py = y + dy;
                    if (px >= 0 && py >= 0 && px < w && py < h && dx * dx + dy * dy <= BubbleEdge * BubbleEdge)
                        mask[py * w + px] = true;
                }
            }
            return mask;
        }

        /// <summary>Wall colour: not an outline, a shadow line, a bubble or paper.</summary>
        private static bool Wall(Color32 c)
        {
            var light = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
            return light > 55f && light < 150f;
        }

        /// <summary>
        /// Fills the masked area from the wall colour round it, so a page can show before its
        /// bubbles do. Lines and highlights next to the hole are not smeared into it.
        /// </summary>
        private static void PaintOut(Pic pic, bool[] mask)
        {
            int w = pic.w, h = pic.h;
            var known = new bool[mask.Length];
            var colour = new Color[mask.Length];
            var unknown = new List<int>();
            for (var i = 0; i < mask.Length; i++)
            {
                colour[i] = pic.p[i];
                if (mask[i]) unknown.Add(i);
                else known[i] = Wall(pic.p[i]);
            }
            var all = unknown.ToArray();

            var next = new List<int>();
            var ring = new List<int>();
            while (unknown.Count > 0)
            {
                next.Clear();
                ring.Clear();
                foreach (var at in unknown)
                {
                    var sum = Color.clear;
                    var count = 0;
                    for (var dy = -6; dy <= 6; dy += 2)
                    for (var dx = -6; dx <= 6; dx += 2)
                    {
                        int x = at % w + dx, y = at / w + dy;
                        if (x < 0 || y < 0 || x >= w || y >= h || !known[y * w + x]) continue;
                        sum += colour[y * w + x];
                        count++;
                    }
                    if (count == 0) next.Add(at);
                    else
                    {
                        colour[at] = sum / count;
                        ring.Add(at);
                    }
                }
                if (ring.Count == 0) break;
                foreach (var at in ring) known[at] = true;
                unknown.Clear();
                unknown.AddRange(next);
            }

            for (var pass = 0; pass < 400; pass++)
                foreach (var at in all)
                {
                    int x = at % w, y = at / w;
                    var sum = Color.clear;
                    var count = 0;
                    if (x > 0 && known[at - 1]) { sum += colour[at - 1]; count++; }
                    if (x < w - 1 && known[at + 1]) { sum += colour[at + 1]; count++; }
                    if (y > 0 && known[at - w]) { sum += colour[at - w]; count++; }
                    if (y < h - 1 && known[at + w]) { sum += colour[at + w]; count++; }
                    if (count > 0) colour[at] = sum / count;
                }

            // The dotted screen tone of the walls.
            foreach (var at in all)
            {
                var dot = new Vector2((at % w) % 12 - 6, (at / w) % 12 - 6).magnitude < 2.6f ? -0.035f : 0f;
                var c = colour[at];
                pic.p[at] = new Color(c.r + dot, c.g + dot, c.b + dot, 1f);
            }
        }

        private static void Comic(int number, out string page, out string[] bubbles, out Rect[] areas)
        {
            var source = Pic.Load($"comic_{number}.png");
            var back = new Pic(source.w, source.h);
            Array.Copy(source.p, back.p, source.p.Length);

            var spots = ComicBubbles[number - 1];
            bubbles = new string[spots.Length];
            areas = new Rect[spots.Length];
            var all = new bool[source.w * source.h];
            for (var i = 0; i < spots.Length; i++)
            {
                var mask = BubbleMask(source, spots[i]);
                var bounds = Bounds(source.w, source.h, mask, 2);
                bubbles[i] = Save(Cut(source, mask, bounds), $"comic_{number}_bubble_{i + 1}");
                areas[i] = ToRect(bounds);
                for (var k = 0; k < all.Length; k++) all[k] |= mask[k];
            }
            PaintOut(back, all);
            page = Save(back, $"comic_{number}_page");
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

        /// <summary>Two nested loops of wire.</summary>
        private static string PaperClip()
        {
            var pic = new Pic(96, 256);
            for (var i = 0; i < pic.p.Length; i++) pic.p[i] = new Color32(30, 14, 40, 0);
            Func<Vector2, float> Loop(float x, float top, float bottom, float radius) =>
                p => Mathf.Abs(SegmentDistance(p, new Vector2(x, top), new Vector2(x, bottom)) - radius) - 4f;
            Paint(pic, Loop(48, 46, 210, 34), Steel, 5f);
            Paint(pic, Loop(53, 80, 192, 17), Steel, 5f);
            return Save(pic, "paper_clip");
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
            ["Scalpel"] = Icon("scalpel", pic =>
            {
                // A curved blade on a long handle.
                Paint(pic, Bar(46, 214, 138, 122, 17), Teal);
                Paint(pic, Bar(132, 128, 154, 106, 11), SteelDark);
                Paint(pic, Shape(146, 92, 186, 40, 224, 24, 230, 46, 212, 84, 168, 118), Steel);
                Paint(pic, Bar(172, 90, 210, 48, 2), SteelDark, 0f);
                Paint(pic, Disc(62, 198, 6), Gold, 5f);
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
            var buttons = new ArtPiece[3];
            var buttonPaths = new string[3];
            TitleButtons(Pic.Load("title.png"), buttons, buttonPaths);
            Drawer(Pic.Load("drawer.png"), out var folders, out var folderAreas, out var befores,
                out var beforeAreas, out var front, out var frontArea);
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

            var frames = Hands(out var sleeve);
            var icons = Icons();
            var paperClip = PaperClip();
            var faces = Pic.Load("portraits.png");
            var calm = Array.ConvertAll(Patients, who => Portrait(faces, who.caseId, who.face, false));
            var hurt = Array.ConvertAll(Patients, who => Portrait(faces, who.caseId, who.face, true));
            var pages = new string[ComicBubbles.Length];
            var bubblePaths = new string[ComicBubbles.Length][];
            var bubbleAreas = new Rect[ComicBubbles.Length][];
            for (var i = 0; i < pages.Length; i++)
                Comic(i + 1, out pages[i], out bubblePaths[i], out bubbleAreas[i]);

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
            for (var i = 0; i < buttons.Length; i++) buttons[i].sprite = Load(buttonPaths[i]);
            art.powerIcon = buttons[0];
            art.gearIcon = buttons[1];
            art.speakerIcon = buttons[2];
            art.drawerBackground = Load(drawerBg);
            art.folders = new ArtPiece[folders.Length];
            for (var i = 0; i < folders.Length; i++)
                art.folders[i] = new ArtPiece { sprite = Load(folders[i]), area = folderAreas[i] };
            art.folderFronts = new ArtPiece[befores.Length];
            for (var i = 0; i < befores.Length; i++)
                if (befores[i] != null)
                    art.folderFronts[i] = new ArtPiece { sprite = Load(befores[i]), area = beforeAreas[i] };
            art.drawerFront = new ArtPiece { sprite = Load(front), area = frontArea };
            art.tileBackground = Load(tile);
            art.paperClip = Load(paperClip);
            art.hands = Array.ConvertAll(hands, Load);
            art.surgeryBackground = Load(surgeryBg);
            art.heartOrgan = new ArtPiece { sprite = Load(organ), area = organArea };
            art.lungs = new ArtPiece[lungs.Length];
            for (var i = 0; i < lungs.Length; i++)
                art.lungs[i] = new ArtPiece { sprite = Load(lungs[i]), area = lungAreas[i] };
            art.surgeryHands = new ArmFrame[frames.Length];
            for (var i = 0; i < frames.Length; i++)
                art.surgeryHands[i] = new ArmFrame { sprite = Load(frames[i].path), tip = frames[i].tip };
            art.patients = new PatientArt[Patients.Length];
            for (var i = 0; i < Patients.Length; i++)
                art.patients[i] = new PatientArt { caseId = Patients[i].caseId, calm = Load(calm[i]), pain = Load(hurt[i]) };
            art.sleeve = Load(sleeve);
            art.comic = new ComicPage[pages.Length];
            for (var i = 0; i < pages.Length; i++)
            {
                var bubbles = new ArtPiece[bubblePaths[i].Length];
                for (var b = 0; b < bubbles.Length; b++)
                    bubbles[b] = new ArtPiece { sprite = Load(bubblePaths[i][b]), area = bubbleAreas[i][b] };
                art.comic[i] = new ComicPage { page = Load(pages[i]), bubbles = bubbles };
            }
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
