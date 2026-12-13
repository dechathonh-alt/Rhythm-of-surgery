using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// Draws a picture or a line of text as if it lay on a sheet of paper seen in perspective.
    /// The sheet is a flat rect; its four corners are moved to where the drawn paper has them,
    /// and everything inside follows.
    /// </summary>
    public sealed class PaperPitch : BaseMeshEffect
    {
        /// <summary>A shape is cut into this many pieces each way, so it bends without creases.</summary>
        private const int Cuts = 8;

        private RectTransform sheet;
        private Perspective map;

        /// <summary>A perspective map from the unit square to four points.</summary>
        public struct Perspective
        {
            private float a, b, c, d, e, f, g, h;

            /// <summary>Corners: bottom left, bottom right, top right, top left.</summary>
            public static Perspective To(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
            {
                var one = p1 - p2;
                var two = p3 - p2;
                var sum = p0 - p1 + p2 - p3;
                var det = one.x * two.y - two.x * one.y;
                var m = new Perspective();
                m.g = (sum.x * two.y - two.x * sum.y) / det;
                m.h = (one.x * sum.y - sum.x * one.y) / det;
                m.a = p1.x - p0.x + m.g * p1.x;
                m.b = p3.x - p0.x + m.h * p3.x;
                m.c = p0.x;
                m.d = p1.y - p0.y + m.g * p1.y;
                m.e = p3.y - p0.y + m.h * p3.y;
                m.f = p0.y;
                return m;
            }

            public Vector2 Point(float u, float v)
            {
                var w = g * u + h * v + 1f;
                return new Vector2((a * u + b * v + c) / w, (d * u + e * v + f) / w);
            }
        }

        /// <summary>Lays every picture and text under <paramref name="root"/> on the sheet.</summary>
        public static void LayOn(RectTransform root, RectTransform sheet, Perspective map)
        {
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                var pitch = graphic.gameObject.AddComponent<PaperPitch>();
                pitch.sheet = sheet;
                pitch.map = map;
                graphic.SetVerticesDirty();
            }
        }

        /// <summary>Where a point of the flat sheet is drawn, both in the sheet's own units.</summary>
        public Vector2 Drawn(Vector2 flat)
        {
            var area = sheet.rect;
            return map.Point((flat.x - area.xMin) / area.width, (flat.y - area.yMin) / area.height);
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || sheet == null) return;

            // Pictures and legacy text are both made of four-cornered pieces.
            var corners = new List<UIVertex>(vh.currentVertCount);
            var vertex = new UIVertex();
            for (var i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                corners.Add(vertex);
            }

            vh.Clear();
            for (var q = 0; q + 3 < corners.Count; q += 4)
            {
                var start = vh.currentVertCount;
                for (var y = 0; y <= Cuts; y++)
                for (var x = 0; x <= Cuts; x++)
                {
                    var u = (float)x / Cuts;
                    var v = (float)y / Cuts;
                    var point = Mix(Mix(corners[q], corners[q + 1], u), Mix(corners[q + 3], corners[q + 2], u), v);
                    var flat = sheet.InverseTransformPoint(transform.TransformPoint(point.position));
                    point.position = transform.InverseTransformPoint(sheet.TransformPoint(Drawn(flat)));
                    vh.AddVert(point);
                }
                for (var y = 0; y < Cuts; y++)
                for (var x = 0; x < Cuts; x++)
                {
                    var at = start + y * (Cuts + 1) + x;
                    vh.AddTriangle(at, at + Cuts + 1, at + Cuts + 2);
                    vh.AddTriangle(at + Cuts + 2, at + 1, at);
                }
            }
        }

        private static UIVertex Mix(UIVertex from, UIVertex to, float t)
        {
            var mixed = from;
            mixed.position = Vector3.Lerp(from.position, to.position, t);
            mixed.uv0 = Vector4.Lerp(from.uv0, to.uv0, t);
            mixed.color = Color32.Lerp(from.color, to.color, t);
            return mixed;
        }
    }
}
