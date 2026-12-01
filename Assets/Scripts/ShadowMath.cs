using System.Collections.Generic;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// The shadow wall is the plane z = 0, seen from the room (negative z).
    /// Wall coordinates are simply world (x, y), which is also the plane Unity's 2D physics uses.
    /// </summary>
    public static class ShadowMath
    {
        /// <summary>Project a room point onto the wall along the light direction (parallel light).</summary>
        public static bool ProjectToWall(Vector3 p, Vector3 lightDir, out Vector2 result)
        {
            result = default;
            if (lightDir.z <= 1e-4f || p.z >= 0f) return false;
            float t = -p.z / lightDir.z;
            Vector3 s = p + lightDir * t;
            result = new Vector2(s.x, s.y);
            return true;
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b)
        {
            return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        }

        /// <summary>Andrew's monotone chain. Returns the hull counter-clockwise (x right, y up).</summary>
        public static List<Vector2> ConvexHull(List<Vector2> input)
        {
            var pts = new List<Vector2>(input);
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            int n = pts.Count;
            if (n < 3) return pts;

            var hull = new Vector2[2 * n];
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                while (k >= 2 && Cross(hull[k - 2], hull[k - 1], pts[i]) <= 1e-7f) k--;
                hull[k++] = pts[i];
            }
            for (int i = n - 2, lower = k + 1; i >= 0; i--)
            {
                while (k >= lower && Cross(hull[k - 2], hull[k - 1], pts[i]) <= 1e-7f) k--;
                hull[k++] = pts[i];
            }

            var result = new List<Vector2>(k - 1);
            for (int i = 0; i < k - 1; i++) result.Add(hull[i]);
            return result;
        }

        /// <summary>Clip a convex polygon to an axis-aligned rectangle (Sutherland-Hodgman).</summary>
        public static List<Vector2> ClipToRect(List<Vector2> poly, Rect r)
        {
            poly = ClipAxis(poly, 0, r.xMin, true);
            poly = ClipAxis(poly, 0, r.xMax, false);
            poly = ClipAxis(poly, 1, r.yMin, true);
            poly = ClipAxis(poly, 1, r.yMax, false);
            return poly;
        }

        static List<Vector2> ClipAxis(List<Vector2> poly, int axis, float bound, bool keepGreater)
        {
            var output = new List<Vector2>(poly.Count + 2);
            if (poly.Count == 0) return output;

            Vector2 prev = poly[poly.Count - 1];
            bool prevIn = Inside(prev, axis, bound, keepGreater);
            foreach (var cur in poly)
            {
                bool curIn = Inside(cur, axis, bound, keepGreater);
                if (curIn)
                {
                    if (!prevIn) output.Add(Intersect(prev, cur, axis, bound));
                    output.Add(cur);
                }
                else if (prevIn)
                {
                    output.Add(Intersect(prev, cur, axis, bound));
                }
                prev = cur;
                prevIn = curIn;
            }
            return output;
        }

        static bool Inside(Vector2 p, int axis, float bound, bool keepGreater)
        {
            float v = p[axis];
            return keepGreater ? v >= bound : v <= bound;
        }

        static Vector2 Intersect(Vector2 a, Vector2 b, int axis, float bound)
        {
            float t = (bound - a[axis]) / (b[axis] - a[axis]);
            return a + (b - a) * t;
        }

        public static float Area(List<Vector2> poly)
        {
            float a = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
                a += p.x * q.y - q.x * p.y;
            }
            return Mathf.Abs(a) * 0.5f;
        }
    }
}
