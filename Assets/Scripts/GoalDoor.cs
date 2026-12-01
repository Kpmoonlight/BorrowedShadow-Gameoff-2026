using System.Collections.Generic;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// The way out of a room (2026-12-02, ArtReview/Goal/goal_cut_sheet.png): a door cut into the wallpaper, warm light
    /// along the cut, dark behind it, and a doorstep in front. Standing on the doorstep wins the room; then the door
    /// peels open along the cut, curling like the old corner did, and the kid walks into the dark.
    /// The doorstep is a real platform (a BoxCollider2D) drawn like the other shadows. Everything is placed from
    /// GameController.windowRect: its bottom edge is the doorstep's top, its width and height are the door's.
    /// </summary>
    public class GoalDoor : MonoBehaviour
    {
        public GameController game;
        public ShadowWall shadowWall;
        [Tooltip("The door swings open on its right edge instead of its left")]
        public bool hingeRight;

        public const float StepWidth = 1.5f, StepThickness = 0.16f;
        const int ArcSteps = 18, Columns = 14, Rows = 10;
        const float OpenTime = .38f;

        Rect door;
        float stepTop;
        Mesh glowMesh, flapMesh, flapBackMesh;
        Material glowMat, coreMat, poolMat, darkMat, flapBackMat;
        MeshRenderer poolRenderer;
        float open, openStart = -1f, proximity, startTime;
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();

        static readonly Color Warm = new Color(1f, .78f, .47f);
        static readonly Color Cut = new Color(1f, .91f, .70f);

        public Vector2 Centre => door.center;
        public Vector3 WorldCentre => new Vector3(door.center.x, door.center.y, 0f);
        public float DoorstepTop => stepTop;
        public bool Opened => openStart >= 0f && Time.time - openStart >= OpenTime;

        void Start()
        {
            if (game == null) game = FindAnyObjectByType<GameController>();
            if (shadowWall == null) shadowWall = FindAnyObjectByType<ShadowWall>();
            door = game.windowRect;
            stepTop = door.yMin;
            startTime = Time.time;
            Build();
        }

        /// <summary>True while the kid stands (feet down, not in the air) on the doorstep.</summary>
        public bool KidOnDoorstep(ShadowPlayer kid)
        {
            if (kid == null || !kid.Grounded) return false;
            Bounds b = kid.WorldBounds;
            float half = StepWidth / 2f;
            return Mathf.Abs(b.min.y - stepTop) < .1f && b.max.x > door.center.x - half + .12f && b.min.x < door.center.x + half - .12f;
        }

        public void BeginOpen() { if (openStart < 0f) openStart = Time.time; }

        // ---------------------------------------------------------------- building

        void Build()
        {
            var sprite = Shader.Find("Sprites/Default");
            glowMat = new Material(sprite) { renderQueue = 2995 };
            coreMat = new Material(sprite) { renderQueue = 2996 };
            poolMat = new Material(sprite) { renderQueue = 2994, mainTexture = SoftDot() };
            darkMat = new Material(sprite) { renderQueue = 2980, color = new Color(.035f, .03f, .045f) };
            flapBackMat = new Material(sprite) { renderQueue = 2982, color = new Color(.93f, .88f, .80f) };

            // the doorstep: a platform, drawn like the shadows around it
            var step = new GameObject("Doorstep");
            step.transform.SetParent(transform, false);
            step.transform.position = new Vector3(door.center.x, stepTop - StepThickness / 2f, -0.01f);
            var box = step.AddComponent<BoxCollider2D>();
            box.size = new Vector2(StepWidth, StepThickness);
            Renderer(step, RoundedRect(StepWidth, StepThickness, .05f),
                shadowWall != null && shadowWall.CoreMaterial != null ? shadowWall.CoreMaterial : darkMat);

            // a warm pool of light lying on the doorstep: this is the spot
            var pool = new GameObject("Doorstep light");
            pool.transform.SetParent(transform, false);
            pool.transform.position = new Vector3(door.center.x, stepTop + .05f, -0.012f);
            poolRenderer = Renderer(pool, Quad(StepWidth * 1.25f, .62f), poolMat);

            // the dark behind the door (hidden by the closed flap), the flap itself (wallpaper front, paper back)
            Renderer(New("Behind the door", -0.004f), Arch(0f), darkMat);
            var wall = game.windowGlass != null ? game.windowGlass.transform.root.Find("Wall") : null;
            Material wallMat = wall != null ? wall.GetComponent<Renderer>().sharedMaterial : flapBackMat;
            flapMesh = new Mesh { name = "Door flap" };
            flapMesh.MarkDynamic();
            Renderer(New("Door flap", 0f), flapMesh, wallMat);
            flapBackMesh = new Mesh { name = "Door flap back" };
            flapBackMesh.MarkDynamic();
            Renderer(New("Door flap back", 0f), flapBackMesh, flapBackMat);

            // the cut: a thin bright line and a wide soft glow along the door's outline
            glowMesh = new Mesh { name = "Door cut glow" };
            glowMesh.MarkDynamic();
            Renderer(New("Door cut glow", -0.014f), glowMesh, glowMat);
            Renderer(New("Door cut", -0.015f), Strip(Outline(), .022f, Cut, 1f, false), coreMat);
            UpdateFlap();
        }

        GameObject New(string name, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 0f, z);
            return go;
        }

        static MeshRenderer Renderer(GameObject go, Mesh mesh, Material mat)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        /// <summary>The door's outline from the bottom-left corner over the arch to the bottom-right corner.</summary>
        List<Vector2> Outline()
        {
            float w = door.width, r = w / 2f, x0 = door.xMin, y0 = door.yMin, spring = door.yMax - r;
            var pts = new List<Vector2> { new Vector2(x0, y0), new Vector2(x0, spring) };
            for (int i = 1; i < ArcSteps; i++)
            {
                float a = Mathf.PI - Mathf.PI * i / ArcSteps;
                pts.Add(new Vector2(door.center.x + r * Mathf.Cos(a), spring + r * Mathf.Sin(a)));
            }
            pts.Add(new Vector2(x0 + w, spring));
            pts.Add(new Vector2(x0 + w, y0));
            return pts;
        }

        float ArchTop(float x)
        {
            float r = door.width / 2f, dx = Mathf.Clamp(x - door.center.x, -r, r);
            return door.yMax - r + Mathf.Sqrt(Mathf.Max(0f, r * r - dx * dx));
        }

        Mesh Arch(float z)
        {
            var pts = Outline();
            var mesh = new Mesh { name = "Door arch" };
            var verts = new List<Vector3> { new Vector3(door.center.x, door.yMin + door.height * .45f, z) };
            foreach (var p in pts) verts.Add(new Vector3(p.x, p.y, z));
            var tris = new List<int>();
            for (int i = 1; i < verts.Count; i++)
            {
                int j = i + 1 < verts.Count ? i + 1 : 1;
                tris.Add(0); tris.Add(j); tris.Add(i);
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A ribbon along a polyline; soft: alpha falls to 0 on both sides of the line.</summary>
        Mesh Strip(List<Vector2> pts, float width, Color color, float alpha, bool soft, Mesh into = null)
        {
            v.Clear(); c.Clear(); t.Clear();
            int lanes = soft ? 3 : 2;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[Mathf.Max(0, i - 1)], b = pts[Mathf.Min(pts.Count - 1, i + 1)];
                Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x);
                if (soft)
                {
                    v.Add(pts[i] + n * width); v.Add(pts[i]); v.Add(pts[i] - n * width);
                    c.Add(new Color(color.r, color.g, color.b, 0f)); c.Add(new Color(color.r, color.g, color.b, alpha)); c.Add(new Color(color.r, color.g, color.b, 0f));
                }
                else
                {
                    v.Add(pts[i] + n * width / 2f); v.Add(pts[i] - n * width / 2f);
                    c.Add(new Color(color.r, color.g, color.b, alpha)); c.Add(new Color(color.r, color.g, color.b, alpha));
                }
                if (i == 0) continue;
                int s0 = (i - 1) * lanes, s1 = i * lanes;
                for (int l = 0; l < lanes - 1; l++)
                {
                    t.Add(s0 + l); t.Add(s1 + l); t.Add(s1 + l + 1);
                    t.Add(s0 + l); t.Add(s1 + l + 1); t.Add(s0 + l + 1);
                }
            }
            var mesh = into ?? new Mesh { name = "Door cut" };
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Quad(float w, float h)
        {
            var mesh = new Mesh { name = "Quad" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-w / 2, -h / 2), new Vector3(w / 2, -h / 2), new Vector3(w / 2, h / 2), new Vector3(-w / 2, h / 2) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh RoundedRect(float w, float h, float r)
        {
            var pts = new List<Vector3>();
            for (int corner = 0; corner < 4; corner++)
            {
                float cx = corner == 0 || corner == 3 ? w / 2 - r : -w / 2 + r;
                float cy = corner < 2 ? h / 2 - r : -h / 2 + r;
                for (int i = 0; i <= 4; i++)
                {
                    float a = (corner * 90f + i * 22.5f) * Mathf.Deg2Rad;
                    pts.Add(new Vector3(cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a)));
                }
            }
            var verts = new List<Vector3> { Vector3.zero };
            verts.AddRange(pts);
            var tris = new List<int>();
            for (int i = 1; i < verts.Count; i++) { tris.Add(0); tris.Add(i + 1 < verts.Count ? i + 1 : 1); tris.Add(i); }
            var mesh = new Mesh { name = "Doorstep" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Texture2D SoftDot()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + .5f) / n * 2f - 1f, dy = (y + .5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color(1, 1, 1, a * a);
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // ---------------------------------------------------------------- every frame

        void LateUpdate()
        {
            if (glowMesh == null) return;
            if (openStart >= 0f) open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - openStart) / OpenTime));

            // brighter as the kid comes near; two slow pulses when the room starts, to show where the way out is
            float target = 0f;
            var kid = game != null ? game.player : null;
            if (kid != null && game.Mode == GameMode.Wall)
            {
                Vector2 k = kid.WorldBounds.center;
                float d = Vector2.Distance(k, new Vector2(door.center.x, stepTop + .45f));
                target = Mathf.InverseLerp(3.6f, .7f, d);
            }
            if (game != null && game.Mode == GameMode.Won) target = 1f;
            proximity = Mathf.MoveTowards(proximity, target, Time.deltaTime / (target > proximity ? .18f : .26f));
            float since = Time.time - startTime;
            float pulse = since < 2.4f ? Mathf.Max(0f, Mathf.Sin(since / 1.2f * Mathf.PI * 2f - Mathf.PI / 2f) * .5f + .5f) * (1f - since / 2.4f) : 0f;
            float bright = Mathf.Clamp01(.55f + .45f * proximity + .45f * pulse) * (1f - .55f * open);
            Strip(Outline(), .26f, Warm, .62f * bright, true, glowMesh);
            if (poolRenderer != null)
                poolMat.color = new Color(Warm.r, Warm.g, Warm.b, (.32f + .45f * proximity + .3f * pulse) * (1f - .7f * open));
            if (open > 0f) UpdateFlap();
        }

        /// <summary>The wallpaper door, curling open from its hinge: each strip turns a little further than the one before.</summary>
        void UpdateFlap()
        {
            float w = door.width, side = hingeRight ? -1f : 1f, hingeX = hingeRight ? door.xMax : door.xMin;
            var front = new List<Vector3>();
            var back = new List<Vector3>();
            var tris = new List<int>();
            var backTris = new List<int>();
            float x = hingeX, z = -0.008f;
            var colX = new float[Columns + 1];
            var colZ = new float[Columns + 1];
            for (int i = 0; i <= Columns; i++)
            {
                colX[i] = x; colZ[i] = z;
                if (i == Columns) break;
                float u = (i + .5f) / Columns;
                float a = open * (70f + 75f * u) * Mathf.Deg2Rad;
                float step = w / Columns;
                x += side * step * Mathf.Cos(a);
                z -= step * Mathf.Sin(a);
            }
            for (int i = 0; i <= Columns; i++)
            {
                float flatX = hingeX + side * w * i / Columns;
                float top = ArchTop(flatX);
                for (int j = 0; j <= Rows; j++)
                {
                    float y = Mathf.Lerp(door.yMin, top, j / (float)Rows);
                    front.Add(new Vector3(colX[i], y, colZ[i]));
                    back.Add(new Vector3(colX[i], y, colZ[i] + .003f));
                }
            }
            for (int i = 0; i < Columns; i++)
                for (int j = 0; j < Rows; j++)
                {
                    int a = i * (Rows + 1) + j, b = a + Rows + 1;
                    // front faces the camera (-z); the hinge side decides which winding that is
                    if (!hingeRight) { tris.Add(a); tris.Add(a + 1); tris.Add(b); tris.Add(b); tris.Add(a + 1); tris.Add(b + 1); }
                    else { tris.Add(a); tris.Add(b); tris.Add(a + 1); tris.Add(b); tris.Add(b + 1); tris.Add(a + 1); }
                    backTris.Add(a); backTris.Add(b); backTris.Add(a + 1); backTris.Add(b); backTris.Add(b + 1); backTris.Add(a + 1);
                }
            flapMesh.Clear();
            flapMesh.SetVertices(front);
            flapMesh.SetTriangles(tris, 0);
            flapMesh.RecalculateNormals();
            flapMesh.RecalculateBounds();
            flapBackMesh.Clear();
            flapBackMesh.SetVertices(back);
            flapBackMesh.SetTriangles(backTris, 0);
            flapBackMesh.RecalculateBounds();
        }
    }
}
