using System.Collections.Generic;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Turns every ShadowCaster in the room into a shadow polygon on the wall.
    /// The same polygon is drawn (mesh) and walked on (PolygonCollider2D), so what you see is what you stand on.
    /// </summary>
    public class ShadowWall : MonoBehaviour
    {
        public SunController sun;
        public Transform roomRoot;
        public Material shadowMaterial;
        public Rect wallRect = new Rect(-8f, 0f, 16f, 9f);
        public float shadowZ = -0.03f;

        [Header("Soft edge (looks only: the solid core is what you stand on)")]
        [Tooltip("Transparent, vertex-coloured material (Sprites/Default)")]
        public Material softEdgeMaterial;
        public float softEdgeWidth = 0.16f;
        [Range(0f, 1f)] public float softEdgeAlpha = 0.5f;

        public class Entry
        {
            public ShadowCaster caster;
            public GameObject go;
            public Mesh mesh;
            public MeshRenderer renderer;
            public PolygonCollider2D collider;
            public Vector2[] points = new Vector2[0];
            public Mesh softMesh;
            public MeshRenderer softRenderer;
            public Matrix4x4 lastPose;
            public Vector3 lastDir;
            public bool computed;
        }

        [Header("Try-out: real shadows (-realshadows)")]
        [Tooltip("Shadow colour by time of day, Dawn .. Dusk: the wall is multiplied by it, so the wallpaper shows through")]
        public Color[] realShadowTints =
        {
            new Color(0.38f, 0.42f, 0.58f), new Color(0.40f, 0.40f, 0.56f), new Color(0.40f, 0.38f, 0.53f),
            new Color(0.44f, 0.36f, 0.48f), new Color(0.50f, 0.33f, 0.42f),
        };
        [Tooltip("Soft edge width by time of day: a low sun gives softer shadows")]
        public float[] realSoftWidths = { 0.16f, 0.12f, 0.10f, 0.12f, 0.18f };

        /// <summary>True when the wall shadows are drawn the try-out way (darkening the wall instead of covering it).</summary>
        public static bool RealShadows { get; private set; }
        Material realCore, realSoft;
        /// <summary>What the shadows are drawn with (the doorstep is drawn with it too, so it reads as one of them).</summary>
        public Material CoreMaterial => RealShadows ? realCore : shadowMaterial;

        readonly List<Entry> entries = new List<Entry>();
        readonly List<Vector3> worldPoints = new List<Vector3>(256);
        readonly List<Vector2> projected = new List<Vector2>(8);
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<int> tris = new List<int>();

        public IReadOnlyList<Entry> Entries => entries;

        void Awake()
        {
            // the wall is darkened by the shadow (paint showing through); -flatshadows brings back the old flat colour
            RealShadows = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-flatshadows") < 0;
            if (RealShadows)
            {
                var shader = Resources.Load<Shader>("ShadowMultiply");
                if (shader != null)
                {
                    // Cores first, then the soft edges, both before the kid and other see-through things.
                    realCore = new Material(shader) { renderQueue = 2990 };
                    realSoft = new Material(shader) { renderQueue = 2991 };
                }
                else RealShadows = false;
            }
            foreach (var caster in roomRoot.GetComponentsInChildren<ShadowCaster>())
            {
                var go = new GameObject("Shadow_" + caster.transform.parent.name + "_" + caster.name);
                go.transform.SetParent(transform, false);
                go.transform.position = Vector3.zero;
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = RealShadows ? realCore : shadowMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var mesh = new Mesh { name = go.name };
                mesh.MarkDynamic();
                mf.sharedMesh = mesh;
                PolygonCollider2D col = null;
                if (caster.solid)
                {
                    col = go.AddComponent<PolygonCollider2D>();
                    col.pathCount = 1;
                }
                var entry = new Entry { caster = caster, go = go, mesh = mesh, renderer = mr, collider = col };
                if (caster.solid && softEdgeMaterial != null && !RealShadows)
                {
                    var soft = new GameObject("SoftEdge");
                    soft.transform.SetParent(go.transform, false);
                    entry.softMesh = new Mesh { name = go.name + "_soft" };
                    entry.softMesh.MarkDynamic();
                    soft.AddComponent<MeshFilter>().sharedMesh = entry.softMesh;
                    entry.softRenderer = soft.AddComponent<MeshRenderer>();
                    entry.softRenderer.sharedMaterial = RealShadows ? realSoft : softEdgeMaterial;
                    entry.softRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    entry.softRenderer.receiveShadows = false;
                }
                entries.Add(entry);
            }
            Recompute();
        }

        void LateUpdate() => Recompute();

        public Entry Find(string furnitureName, string partName)
        {
            foreach (var e in entries)
                if (e.caster.name == partName && e.caster.transform.parent.name == furnitureName) return e;
            return null;
        }

        public Entry Find(ShadowCaster caster)
        {
            foreach (var e in entries)
                if (e.caster == caster) return e;
            return null;
        }

        /// <summary>Axis-aligned bounds of a caster's current wall shadow.</summary>
        public bool TryGetBounds(ShadowCaster caster, out Rect rect)
        {
            rect = default;
            var e = Find(caster);
            if (e == null || e.points.Length == 0) return false;
            Vector2 min = e.points[0], max = e.points[0];
            foreach (var p in e.points)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        public void Recompute()
        {
            if (sun == null) return;
            Vector3 dir = sun.Direction;
            float softWidth = softEdgeWidth, softAlpha = softEdgeAlpha;
            if (RealShadows)
            {
                Color tint = Sample(realShadowTints, sun.TimePosition);
                realCore.color = tint;
                realSoft.color = tint;
                softWidth = Sample(realSoftWidths, sun.TimePosition);
                softAlpha = 1f;
            }

            foreach (var e in entries)
            {
                // Nothing moved and the sun stood still: the shadow is the same as last frame.
                var pose = e.caster.transform.localToWorldMatrix;
                if (e.computed && pose == e.lastPose && dir == e.lastDir) continue;
                e.computed = true;
                e.lastPose = pose;
                e.lastDir = dir;

                e.caster.GetWorldPoints(worldPoints);
                projected.Clear();
                foreach (var c in worldPoints)
                    if (ShadowMath.ProjectToWall(c, dir, out var p)) projected.Add(p);

                List<Vector2> poly = projected.Count >= 3 ? Simplify(ShadowMath.ConvexHull(projected)) : new List<Vector2>();
                poly = ShadowMath.ClipToRect(poly, wallRect);
                bool visible = poly.Count >= 3 && ShadowMath.Area(poly) > 1e-4f;

                if (!visible)
                {
                    if (e.points.Length != 0)
                    {
                        e.points = new Vector2[0];
                        e.mesh.Clear();
                    }
                    e.renderer.enabled = false;
                    if (e.softRenderer != null) e.softRenderer.enabled = false;
                    if (e.collider != null) e.collider.enabled = false;
                    continue;
                }

                e.renderer.enabled = true;
                if (e.softRenderer != null) e.softRenderer.enabled = true;
                if (e.collider != null) e.collider.enabled = true;
                if (SamePoints(e.points, poly)) continue;

                e.points = poly.ToArray();
                if (e.collider != null) e.collider.SetPath(0, e.points);

                verts.Clear();
                tris.Clear();
                // Non-solid shadows (ropes) are drawn just in front of solid ones so they stay readable.
                float z = e.caster.solid ? shadowZ : shadowZ - 0.012f;
                foreach (var p in poly) verts.Add(new Vector3(p.x, p.y, z));
                // Hull is counter-clockwise; the camera looks along +z, so reverse for front faces.
                for (int i = 1; i < poly.Count - 1; i++)
                {
                    tris.Add(0);
                    tris.Add(i + 1);
                    tris.Add(i);
                }
                e.mesh.Clear();
                e.mesh.SetVertices(verts);
                e.mesh.SetTriangles(tris, 0);
                e.mesh.RecalculateBounds();
                if (e.softMesh != null) BuildSoftEdge(e.softMesh, poly, z + 0.002f, softWidth, softAlpha);
            }
        }

        readonly List<Vector3> softVerts = new List<Vector3>();
        readonly List<Color> softColors = new List<Color>();
        readonly List<int> softTris = new List<int>();
        readonly List<Vector2> clean = new List<Vector2>();

        /// <summary>
        /// A band around the hard shadow that fades from half-dark to clear, with round corners:
        /// the shadow reads as soft light, while its solid core (the platform) stays exactly where it was.
        /// </summary>
        void BuildSoftEdge(Mesh mesh, List<Vector2> poly, float z, float width, float alpha)
        {
            clean.Clear();
            foreach (var p in poly)
                if (clean.Count == 0 || (p - clean[clean.Count - 1]).sqrMagnitude > 1e-6f) clean.Add(p);
            if (clean.Count > 2 && (clean[0] - clean[clean.Count - 1]).sqrMagnitude <= 1e-6f) clean.RemoveAt(clean.Count - 1);
            mesh.Clear();
            int n = clean.Count;
            if (n < 3) return;

            Color baseColor = RealShadows ? Color.white : shadowMaterial != null ? shadowMaterial.color : Color.black;
            var inner = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            var outer = new Color(baseColor.r, baseColor.g, baseColor.b, 0f);
            softVerts.Clear();
            softColors.Clear();
            softTris.Clear();

            const int arc = 4;
            var firstOuter = new int[n];
            var lastOuter = new int[n];
            var innerIndex = new int[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = clean[(i + n - 1) % n], cur = clean[i], next = clean[(i + 1) % n];
                Vector2 e1 = (cur - prev).normalized, e2 = (next - cur).normalized;
                Vector2 n1 = new Vector2(e1.y, -e1.x), n2 = new Vector2(e2.y, -e2.x); // outward (hull is counter-clockwise)
                float a1 = Mathf.Atan2(n1.y, n1.x), a2 = Mathf.Atan2(n2.y, n2.x);
                float da = Mathf.DeltaAngle(a1 * Mathf.Rad2Deg, a2 * Mathf.Rad2Deg) * Mathf.Deg2Rad;

                innerIndex[i] = softVerts.Count;
                softVerts.Add(new Vector3(cur.x, cur.y, z));
                softColors.Add(inner);
                firstOuter[i] = softVerts.Count;
                for (int k = 0; k <= arc; k++)
                {
                    float a = a1 + da * k / arc;
                    var o = cur + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * width;
                    softVerts.Add(new Vector3(o.x, o.y, z));
                    softColors.Add(outer);
                    if (k > 0) { softTris.Add(innerIndex[i]); softTris.Add(softVerts.Count - 2); softTris.Add(softVerts.Count - 1); }
                }
                lastOuter[i] = softVerts.Count - 1;
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                softTris.Add(innerIndex[i]); softTris.Add(lastOuter[i]); softTris.Add(firstOuter[j]);
                softTris.Add(innerIndex[i]); softTris.Add(firstOuter[j]); softTris.Add(innerIndex[j]);
            }
            mesh.SetVertices(softVerts);
            mesh.SetColors(softColors);
            mesh.SetTriangles(softTris, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>Drop hull points that are almost on top of, or in line with, their neighbours.</summary>
        static List<Vector2> Simplify(List<Vector2> hull)
        {
            if (hull.Count <= 8) return hull;
            var kept = new List<Vector2>(hull.Count);
            foreach (var p in hull)
                if (kept.Count == 0 || (p - kept[kept.Count - 1]).sqrMagnitude > 0.0004f) kept.Add(p);
            if (kept.Count > 3 && (kept[0] - kept[kept.Count - 1]).sqrMagnitude <= 0.0004f) kept.RemoveAt(kept.Count - 1);
            for (int i = 0; kept.Count > 4 && i < kept.Count; )
            {
                Vector2 a = kept[(i + kept.Count - 1) % kept.Count], b = kept[i], c = kept[(i + 1) % kept.Count];
                float cross = (b.x - a.x) * (c.y - b.y) - (b.y - a.y) * (c.x - b.x);
                if (Mathf.Abs(cross) < 1e-5f) kept.RemoveAt(i);
                else i++;
            }
            return kept;
        }

        static Color Sample(Color[] values, float t)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(t), 0, values.Length - 1), j = Mathf.Min(i + 1, values.Length - 1);
            return Color.Lerp(values[i], values[j], t - i);
        }

        static float Sample(float[] values, float t)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(t), 0, values.Length - 1), j = Mathf.Min(i + 1, values.Length - 1);
            return Mathf.Lerp(values[i], values[j], t - i);
        }

        static bool SamePoints(Vector2[] a, List<Vector2> b)
        {
            if (a.Length != b.Count) return false;
            for (int i = 0; i < a.Length; i++)
                if ((a[i] - b[i]).sqrMagnitude > 1e-8f) return false;
            return true;
        }
    }
}
