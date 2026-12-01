using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorrowedShadow
{
    /// <summary>
    /// The way out of a room: a corner of the wallpaper (plan: ArtSource/Goal/goal_plan.md).
    /// Closed, it is a crease and a thin slit of warm light, with a flat contact shadow beside it; walking near
    /// brightens the slit but the paper stays down. On the touch (GameController.Win) the corner peels open in
    /// 0.26 s and shows home (HomeAtDusk) behind it; the kid jumps in at its own size and drops behind the
    /// opening's lower lip (GameController clips it there, using <see cref="Lip"/>), then the page turns
    /// (PageTurn). In Room 01 a paper leaf drifts out of the slit the first time you see it.
    /// </summary>
    [ExecuteAlways]
    public class GoalBeacon : MonoBehaviour
    {
        public GameController game;

        // Older room assets have a separate aura outside this transform.
        [HideInInspector] public Renderer halo;

        // Existing binary level files also serialize the old rays after the aura.
        [HideInInspector] public Transform rays;
        [HideInInspector] public Renderer[] rayRenderers;
        [HideInInspector] public Color haloColor, rayColor;
        [HideInInspector] public float period, breathe, rayTurnSpeed;

        readonly List<Vector3> vertices = new List<Vector3>(1400);
        readonly List<Color> colors = new List<Color>(1400);
        readonly List<int> triangles = new List<int>(6000);
        readonly List<Vector2> uvs = new List<Vector2>(1800);
        readonly List<int> viewIndices = new List<int>(240);
        Material viewMaterial;
        const int Rows = 36;
        const int Columns = 13;
        // Thin paper picks up the wall pigment below. Keep the fold matte, even at its crest.
        static readonly Color Crease = new Color(.30f, .26f, .21f);
        static readonly Color Linen = new Color(.85f, .78f, .65f);
        static readonly Color Flax = new Color(.72f, .65f, .52f);
        static readonly Color MeadowShade = new Color(.24f, .27f, .23f);
        static readonly Color EveningSky = new Color(.54f, .44f, .36f);
        static readonly Color SlitCore = new Color(1f, .902f, .659f);   // #FFE6A8
        static readonly Color SlitWarm = new Color(.91f, .667f, .329f); // #E8AA54

        // The exit, in seconds from the touch.
        public const float RevealTime = .26f;
        public const float HoldUntil = .38f;
        const float CoreWidth = .016f;      // half-width of the slit's core, in goal units (about 2 px at 1080p)

        readonly List<Renderer> hiddenLegacy = new List<Renderer>();
        Mesh mesh;
        GameObject surface;
        float opened;                       // A: 0 = lying flat, 1 = open wide enough for the kid
        float glow = .38f;                  // weight of the slit's warm core
        float enteredAt;
        float exitAt = -1f;
        float glowAtTouch;
        bool pageTurning;

        // the Room 01 leaf
        SpriteRenderer leaf;
        float leafStart = -1f;
        bool leafSeenInPreview, leafReplayedOnWall;

        void OnEnable() => enteredAt = Time.time;

        /// <summary>The kid touched the corner: open it, now.</summary>
        public void BeginExit()
        {
            exitAt = Time.time;
            glowAtTouch = glow;
            if (leaf != null) leaf.enabled = false;
        }

        /// <summary>The page is turning: the slit has done its work.</summary>
        public void PageTurning() => pageTurning = true;

        float ExitClock => exitAt < 0f ? -1f : Time.time - exitAt;

        void LateUpdate()
        {
            if (!game || !game.windowGlass || !game.shadowWall || !game.shadowWall.softEdgeMaterial) return;
            if (!surface) CreateSurface();
            if (!Application.isPlaying) return;

            float age = Time.time - enteredAt;
            float t = ExitClock;
            if (t < 0f)
            {
                // Closed. Near: the slit brightens (as the wall mode always measured it), the paper stays down.
                float distance = Vector2.Distance(game.player.transform.position, game.windowRect.center);
                float nearby = game.Mode == GameMode.Wall ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.7f, 3.6f, distance)) : 0f;
                float want = .38f + .30f * nearby;
                float rate = want > glow ? 1f / .18f : 1f / .26f;
                glow = Mathf.MoveTowards(glow, want, Time.deltaTime * rate * .30f);
                opened = 0f;
            }
            else
            {
                float k = Mathf.Clamp01(t / RevealTime);
                opened = 1f - (1f - k) * (1f - k) * (1f - k);        // the free corner first, then the view
                if (t < .12f) glow = Mathf.Lerp(glowAtTouch, .85f, t / .12f);
                else if (t < RevealTime) glow = Mathf.Lerp(.85f, .60f, (t - .12f) / (RevealTime - .12f));
                else if (t < HoldUntil) glow = .60f;
                else glow = Mathf.MoveTowards(glow, .35f, Time.deltaTime * .25f / .42f);
                if (pageTurning) glow = Mathf.MoveTowards(glow, 0f, Time.deltaTime / .15f);
            }
            Draw(opened, glow);
            UpdateLeaf(age);
        }

        void CreateSurface()
        {
            // Serialized older levels (including previously built players) carry the old window meshes.
            foreach (var old in GetComponentsInChildren<Renderer>(true)) HideLegacy(old);
            HideLegacy(halo);
            if (rayRenderers != null)
                foreach (var old in rayRenderers) HideLegacy(old);

            surface = new GameObject("Lifted shadow corner") { hideFlags = HideFlags.HideAndDontSave };
            surface.layer = game.windowGlass.gameObject.layer;
            surface.transform.SetParent(transform, false);
            Rect goal = game.windowRect;
            surface.transform.position = new Vector3(goal.center.x, goal.center.y, -.016f);
            float facing = goal.center.x < 0f ? -1f : 1f;
            surface.transform.localScale = new Vector3(goal.width * facing, goal.height, 1f);
            mesh = new Mesh { name = "Shadow fold", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.AddComponent<MeshRenderer>();
            var baseMaterial = game.shadowWall.softEdgeMaterial;
            var landscape = Resources.Load<Texture2D>("HomeAtDusk");
            if (landscape)
            {
                viewMaterial = new Material(baseMaterial) { mainTexture = landscape, hideFlags = HideFlags.HideAndDontSave };
                renderer.sharedMaterials = new[] { baseMaterial, viewMaterial };
            }
            else renderer.sharedMaterial = baseMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            opened = 0f;
            Draw(opened, glow);

            if (Application.isPlaying && game.gameObject.scene.name == "Room01")
            {
                var texture = Resources.Load<Texture2D>("GoalLeaf");
                if (texture != null)
                {
                    var go = new GameObject("Goal leaf") { layer = surface.layer };
                    go.transform.SetParent(transform, false);
                    leaf = go.AddComponent<SpriteRenderer>();
                    leaf.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100f);
                    leaf.sortingOrder = 5;
                    leaf.enabled = false;
                }
            }
        }

        void HideLegacy(Renderer old)
        {
            if (!old || old.forceRenderingOff) return;
            old.forceRenderingOff = true;
            hiddenLegacy.Add(old);
        }

        void OnDisable()
        {
            foreach (var old in hiddenLegacy)
                if (old) old.forceRenderingOff = false;
            hiddenLegacy.Clear();
            if (Application.isPlaying) { Destroy(surface); Destroy(mesh); Destroy(viewMaterial); if (leaf) Destroy(leaf.gameObject); }
            else { DestroyImmediate(surface); DestroyImmediate(mesh); DestroyImmediate(viewMaterial); }
            surface = null;
            mesh = null;
            viewMaterial = null;
            leaf = null;
        }

        static Color Opacity(Color c, float alpha) { c.a = alpha; return c; }

        void Vertex(float x, float y, Color tint, float depth = 0f)
        {
            vertices.Add(new Vector3(x, y, depth));
            colors.Add(tint);
        }

        void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }

        /// <summary>The paper's free edge and attached edge at height v (0 = bottom, 1 = the fixed tip), goal units.</summary>
        static void Edges(float v, float opening, out float lip, out float edge, out float y, out float foot, out float width)
        {
            float taper = 1f - v;
            float bow = Mathf.Sin(Mathf.PI * v);
            edge = .43f + .075f * v + .036f * bow;
            // Ease into both corners so the opening has a gently turned foot.
            edge -= .036f * Mathf.Pow(Mathf.Max(1f - v / .10f, 0f), 2f);
            width = (.015f + 1.41f * opening) * (taper + .20f * bow);
            lip = edge - width;
            y = Mathf.Lerp(-.48f, .71f, v);
            foot = (.09f + .05f * opening) * taper * taper;
        }

        /// <summary>
        /// The opening's lower lip in world space, from the free edge's foot to the attached edge's foot.
        /// Anything of the kid below this line (between the two x's) is behind the wallpaper.
        /// </summary>
        public bool Lip(out Vector2 from, out Vector2 to)
        {
            from = to = Vector2.zero;
            if (!surface) return false;
            Edges(0f, opened, out float lip, out float edge, out float y, out float foot, out _);
            from = surface.transform.TransformPoint(new Vector3(lip, y + foot, 0f));
            to = surface.transform.TransformPoint(new Vector3(edge, y, 0f));
            return true;
        }

        /// <summary>Where in the open corner the kid aims for: the middle of the opening, a little above its lip.</summary>
        public Vector2 Inside
        {
            get
            {
                if (!surface) return game.windowRect.center;
                Edges(.22f, Mathf.Max(opened, 1f), out float lip, out float edge, out float y, out float foot, out _);
                return surface.transform.TransformPoint(new Vector3((lip + edge) * .5f, y + foot * .5f, 0f));
            }
        }

        /// <summary>The page should start turning from the screen corner nearest the goal.</summary>
        public Vector3 WorldCentre => surface ? surface.transform.position : (Vector3)game.windowRect.center;

        void Draw(float opening, float slit)
        {
            vertices.Clear(); colors.Clear(); triangles.Clear(); viewIndices.Clear();
            for (int row = 0; row <= Rows; row++)
            {
                float v = row / (float)Rows;
                float taper = 1f - v;
                Edges(v, opening, out float lip, out float edge, out float y, out float foot, out float width);
                float bow = Mathf.Sin(Mathf.PI * v);
                float roll = (.035f + .40f * opening) * (taper + .62f * bow);
                float lift = roll * .47f * taper;
                float depth = roll * .27f;
                float hem = Mathf.Min(.011f, width * .07f);

                // Contact shadow and turned paper. Let the room's actual wallpaper show
                // through on the attached side; the free edge has a solid linen underside.
                // Closed, the paper lies flat: no underside, just a dark free edge, the slit of light in the gap
                // and the crease on the attached side. Its back shows as it opens.
                float back = Mathf.Clamp01(opening * 7f);
                float closed = 1f - Mathf.Clamp01(opening * 5f);
                Color light = Opacity(SlitCore, Mathf.Min(1f, slit * 1.2f));
                Vertex(lip - roll * 1.33f, y + foot + lift * .62f, Opacity(Crease, 0f));
                Vertex(lip - roll * 1.08f, y + foot + lift * .56f, Opacity(Crease, .16f * taper));
                Vertex(lip - roll,         y + foot + lift * .58f, Opacity(Flax, .24f * back), -.001f);
                Vertex(lip - roll * .76f,  y + foot + lift * .79f, Opacity(Linen, .53f * back), -depth * .56f);
                Vertex(lip - roll * .46f,  y + foot + lift * .70f, Opacity(Linen, .79f * back), -depth);
                Vertex(lip - roll * .18f,  y + foot + lift * .36f, Opacity(Flax, .91f * back), -depth * .70f);
                // (lines under ~2 px break into dots without anti-aliasing: keep the closed edges faint and soft)
                Vertex(lip,                y + foot, Opacity(Color.Lerp(Flax, Crease, .42f), Mathf.Lerp(1f, .16f, closed)), -depth * .19f);
                Vertex(lip + hem,          y + foot, Color.Lerp(Linen, light, closed));
                Color interior = Color.Lerp(Color.Lerp(MeadowShade, EveningSky, v), light, closed);
                Vertex(lip + width * .23f, y + foot * .77f, interior);
                Vertex(edge - hem,         y, interior);
                Vertex(edge,               y, Opacity(Crease, Mathf.Lerp(.67f, .30f, closed)));
                Vertex(edge + .027f * taper, y, Opacity(Crease, .14f * taper));
                Vertex(edge + .075f * taper, y, Opacity(Crease, 0f));

                if (row != 0)
                {
                    int a = (row - 1) * Columns;
                    for (int col = 0; col < Columns - 1; col++, a++)
                        Quad(a, a + 1, a + Columns + 1, a + Columns);
                }
            }

            // Closed, the scene behind is hidden: only the slit says something is there.
            if (viewMaterial && opening > .02f) DrawView(opening);
            DrawSlit(opening, slit);

            // When the leaf leaves, discard its indices before shortening the vertex buffer.
            if (mesh.vertexCount != vertices.Count) mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.subMeshCount = viewMaterial ? 2 : 1;
            mesh.SetTriangles(triangles, 0);
            if (viewMaterial)
            {
                uvs.Clear();
                foreach (Vector3 p in vertices)
                    uvs.Add(new Vector2(Mathf.Clamp01(.63f + p.x * .67f), Mathf.Clamp01(.09f + (p.y + .48f) * .72f)));
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(viewIndices, 1);
            }
        }

        /// <summary>
        /// Warm light along the free edge: nothing at the fixed tip, widest in the lower third, a short turn at the
        /// foot. A cream core, with a little amber bleeding toward the inside of the free edge.
        /// </summary>
        void DrawSlit(float opening, float weight)
        {
            if (weight <= .001f) return;
            int first = vertices.Count;
            for (int row = 0; row <= Rows; row++)
            {
                float v = row / (float)Rows;
                Edges(v, opening, out float lip, out float edge, out float y, out float foot, out float width);
                float shape = Mathf.Pow(1f - v, .65f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / .10f));
                shape = Mathf.Max(shape, .35f * (1f - Mathf.Clamp01(v / .10f)));   // the short turn at the foot
                float core = CoreWidth * shape;
                // On the free edge while it is closed; it rides the moving inner edge as the corner opens.
                float centre = lip + Mathf.Min(width * .5f, .012f);
                float cy = y + foot;
                Vertex(centre - core * 1.6f, cy, Opacity(SlitWarm, 0f), -.002f);
                Vertex(centre - core * .6f,  cy, Opacity(SlitCore, Mathf.Min(1f, weight * 1.1f) * shape), -.002f);
                Vertex(centre,               cy, Opacity(SlitCore, Mathf.Min(1f, weight * 1.4f) * Mathf.Min(1f, shape * 1.4f)), -.002f);
                Vertex(centre + core,        cy, Opacity(Color.Lerp(SlitCore, SlitWarm, .55f), weight * .8f * shape), -.002f);
                Vertex(centre + core * 3.6f, cy, Opacity(SlitWarm, 0f), -.002f);
                if (row == 0) continue;
                int a = first + (row - 1) * 5;
                for (int col = 0; col < 4; col++, a++) Quad(a, a + 1, a + 6, a + 5);
            }
        }

        void DrawView(float opening)
        {
            int first = vertices.Count;
            for (int row = 0; row <= Rows; row++)
            {
                int baseIndex = row * Columns;
                Vector3 left = vertices[baseIndex + 7];
                Vector3 right = vertices[baseIndex + 9];
                // The shaded reveal belongs to the opening. Its centre keeps the painting's
                // original dusk colours and the one lit window.
                Color shade = Color.Lerp(new Color(.61f,.59f,.55f), new Color(.79f,.76f,.69f), opening);
                Color face = new Color(.91f,.88f,.82f);
                Vertex(left.x, left.y, shade, -.0015f);
                Vector3 shoulder = Vector3.Lerp(left, right, .18f);
                Vertex(shoulder.x, shoulder.y, face, -.0015f);
                Vertex(right.x, right.y, Color.Lerp(face, shade, .22f), -.0015f);
                if (row == 0) continue;
                int i = first + (row - 1) * 3;
                for (int col = 0; col < 2; col++, i++)
                {
                    viewIndices.Add(i); viewIndices.Add(i+1); viewIndices.Add(i+3);
                    viewIndices.Add(i+3); viewIndices.Add(i+1); viewIndices.Add(i+4);
                }
            }
        }

        /// <summary>
        /// Room 01 only: a paper leaf slips out of the slit's lower third the first time the corner is seen (in the
        /// wall preview, or on the wall), drifts down into the room for 2.2 s and fades. Plays again once on the
        /// first visit to the wall if the preview already showed it. Stops for good when the kid touches the corner.
        /// </summary>
        void UpdateLeaf(float age)
        {
            if (leaf == null || exitAt >= 0f) return;
            bool previewShows = game.Mode == GameMode.Room && game.previewCamera != null && game.previewCamera.enabled;
            bool wallShows = game.Mode == GameMode.Wall;
            if (leafStart < 0f && (previewShows || wallShows))
            {
                leafStart = Time.time + .45f;
                leafSeenInPreview = previewShows;
            }
            else if (leafStart >= 0f && wallShows && leafSeenInPreview && !leafReplayedOnWall && Time.time > leafStart + 2.2f)
            {
                leafStart = Time.time + .45f;
                leafReplayedOnWall = true;
            }
            if (leafStart < 0f) return;
            float t = (Time.time - leafStart) / 2.2f;
            if (t < 0f || t > 1f) { leaf.enabled = false; return; }

            Edges(.30f, 0f, out float lip, out _, out float y, out float foot, out _);
            Vector3 from = surface.transform.TransformPoint(new Vector3(lip, y + foot, 0f));
            Rect goal = game.windowRect;
            float inward = goal.center.x < 0f ? 1f : -1f;           // toward the middle of the room
            float drift = Mathf.SmoothStep(0f, 1f, t);
            Vector3 p = from
                + Vector3.right * inward * (.95f * goal.width * drift + .06f * Mathf.Sin(t * 7f))
                + Vector3.down * (.8f * goal.height * (t * .35f + drift * .65f));
            p.z = -.03f;
            leaf.transform.position = p;
            float size = .20f;                                       // about 20 px on a 1080p wall
            leaf.transform.localScale = Vector3.one * size / (leaf.sprite.rect.width / leaf.sprite.pixelsPerUnit);
            leaf.transform.rotation = Quaternion.Euler(0f, 0f, inward * (-35f + 25f * Mathf.Sin(t * Mathf.PI)));
            float alpha = Mathf.Clamp01(t * 2.2f / .25f) * Mathf.Clamp01((1f - t) * 2.2f / .35f);
            leaf.color = new Color(1f, 1f, 1f, alpha);
            leaf.enabled = true;
        }
    }
}
