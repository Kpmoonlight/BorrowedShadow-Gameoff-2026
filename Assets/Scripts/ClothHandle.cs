using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// The woven loop on the front of every piece you can drag ("Cloth handle", added by RoomArt.Strap), made to
    /// behave and look like a short jute rope. It is the only part of the furniture the mouse can take hold of.
    /// Held, the loop swings round its two tabs to point at the hand, giving only a little (jute barely stretches);
    /// let go, it settles back with a short, heavy sway. It also swings behind the piece while it glides, and
    /// sways when the pointer first touches it. Added at runtime by RoomEditor; the small mesh is bent on the CPU.
    /// Look: Resources/JuteRope.shader, the model's own colours with twisted plies and fibres on top.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class ClothHandle : MonoBehaviour
    {
        // The loop hangs from two tabs at the top (y = 0) down to its lowest point (y = -0.347), in its own space.
        const float AnchorY = -0.05f;
        const float BottomY = -0.347f;
        static readonly Vector3 Pivot = new Vector3(0f, -0.03f, -0.034f);
        const float MaxSwing = 80f;         // degrees from hanging straight down
        const float MaxStretch = 0.10f;     // jute gives a tenth at most
        const float SwingStiffness = 70f;   // a heavy rope: slower than a spring band
        const float SwingDamping = 0.55f;   // fraction of critical damping: one or two short sways, no wobble
        const float GripLift = 0.35f;       // on the grab the loop's bottom moves this share of the way to the hand
        const float Trail = 0.06f;          // seconds of the piece's own screen motion it swings back by, when not held

        public Furniture Owner { get; private set; }
        public bool Held { get; private set; }

        Mesh mesh;
        Vector3[] rest, bent;
        float[] weight;
        Vector3 swing, swingVelocity;       // rotation vector (axis * radians), local space
        float stretch, stretchVelocity;
        Vector2 grabFromBottom;             // where on the loop it was taken, in screen pixels from the loop's bottom
        Vector2 lastBottomScreen;
        bool hasLastBottom, isBent;
        Camera cam;

        /// <summary>A good point to take hold of: the middle of the loop, in world space.</summary>
        public Vector3 GrabPoint => transform.TransformPoint(new Vector3(0f, -0.24f, -0.04f));

        static Vector3 RestBottomLocal => new Vector3(0f, BottomY, Pivot.z);
        Vector3 RestBottom => transform.TransformPoint(RestBottomLocal);

        public void Setup(Furniture owner, Camera camera)
        {
            Owner = owner;
            cam = camera;
            var filter = GetComponent<MeshFilter>();
            mesh = filter.mesh; // own copy, bent below
            mesh.MarkDynamic();
            rest = mesh.vertices;
            bent = (Vector3[])rest.Clone();
            weight = new float[rest.Length];
            for (int i = 0; i < rest.Length; i++)
            {
                float w = Mathf.Clamp01((AnchorY - rest[i].y) / (AnchorY - BottomY));
                weight[i] = w * w * (3f - 2f * w); // smooth: the tabs stay put, the bottom follows the hand
            }
            DressAsJute(filter.GetComponent<MeshRenderer>());

            // A generous box around the loop, a little proud of the furniture's front, so it is easy to point at.
            var box = gameObject.AddComponent<BoxCollider>();
            Bounds b = mesh.bounds;
            box.center = b.center + new Vector3(0f, -0.02f, -0.05f);
            box.size = b.size + new Vector3(0.18f, 0.18f, 0.12f);
        }

        /// <summary>Rope coordinates for the jute shader: along the loop and across it, in metres.</summary>
        void DressAsJute(MeshRenderer renderer)
        {
            var shader = Resources.Load<Shader>("JuteRope");
            if (shader == null || renderer == null) return;
            var colours = mesh.colors32;
            var uv = new Vector2[rest.Length];
            var centre = new Vector2(0f, -0.02f);
            const float radius = 0.30f;
            for (int i = 0; i < rest.Length; i++)
            {
                Vector3 p = rest[i];
                bool rope = colours.Length == rest.Length && colours[i].b > colours[i].r + 10; // the teal cloth, not the tabs
                if (!rope) { uv[i] = new Vector2(p.x - 10f, p.y); continue; }
                Vector2 d = new Vector2(p.x, p.y) - centre;
                float angle = Mathf.Atan2(d.x, -d.y);            // 0 at the bottom of the loop, up each side
                uv[i] = new Vector2(angle * radius, (d.magnitude - radius) + p.z * 0.8f);
            }
            mesh.uv = uv;
            var old = renderer.sharedMaterial;
            var jute = new Material(shader) { name = "Jute rope" };
            if (old != null && old.mainTexture != null) jute.mainTexture = old.mainTexture; // the wood grain, read as fibres
            renderer.sharedMaterial = jute;
        }

        public void Grab(Vector2 pointer)
        {
            Held = true;
            grabFromBottom = pointer - (Vector2)cam.WorldToScreenPoint(RestBottom);
        }

        public void Release() => Held = false;

        /// <summary>A little sideways sway, when the pointer first comes onto the loop.</summary>
        public void Nudge()
        {
            if (Held) return;
            Vector3 toward = transform.InverseTransformDirection(cam.transform.forward);
            swingVelocity += toward.normalized * 1.6f; // turning about the view axis swings it sideways on screen
        }

        void LateUpdate()
        {
            if (mesh == null || cam == null) return;
            Vector3 bottom = RestBottom;
            Vector2 bottomScreen = cam.WorldToScreenPoint(bottom);

            // Where the loop's bottom wants to be, in screen pixels from where it hangs.
            Vector2 wantScreen;
            if (Held)
                wantScreen = (GameInput.MousePosition - bottomScreen) - grabFromBottom * (1f - GripLift);
            else
            {
                Vector2 motion = hasLastBottom && Time.deltaTime > 0f ? (bottomScreen - lastBottomScreen) / Time.deltaTime : Vector2.zero;
                wantScreen = -motion * Trail;
            }
            lastBottomScreen = bottomScreen;
            hasLastBottom = true;

            // Pixels -> metres in the plane facing the camera at the loop, then into the loop's own space.
            float distance = Vector3.Dot(bottom - cam.transform.position, cam.transform.forward);
            float metresPerPixel = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
            Vector3 want = (cam.transform.right * wantScreen.x + cam.transform.up * wantScreen.y) * metresPerPixel;
            want = transform.InverseTransformVector(want);

            // The rope points from its tabs toward where the bottom wants to be; it swings rather than stretches.
            Vector3 hang = RestBottomLocal - Pivot;
            Vector3 reach = hang + want;
            float length = hang.magnitude;
            Vector3 axis = Vector3.Cross(hang, reach);
            float angle = Vector3.Angle(hang, reach);
            Vector3 targetSwing = axis.sqrMagnitude > 1e-10f
                ? axis.normalized * Mathf.Min(angle, MaxSwing) * Mathf.Deg2Rad
                : Vector3.zero;
            float targetStretch = Held ? Mathf.Clamp(reach.magnitude / length - 1f, 0f, 3f) : 0f;
            targetStretch = MaxStretch * (1f - Mathf.Exp(-targetStretch * 2f)); // gives a little, then no more

            // Damped springs toward it, in two half steps for stability at low frame rates.
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f) * 0.5f;
            float c = 2f * SwingDamping * Mathf.Sqrt(SwingStiffness);
            const float stretchStiffness = 220f;
            float cs = 2f * 0.9f * Mathf.Sqrt(stretchStiffness);
            for (int s = 0; s < 2; s++)
            {
                swingVelocity += ((targetSwing - swing) * SwingStiffness - swingVelocity * c) * dt;
                swing += swingVelocity * dt;
                stretchVelocity += ((targetStretch - stretch) * stretchStiffness - stretchVelocity * cs) * dt;
                stretch += stretchVelocity * dt;
            }

            if (!Held && swing.sqrMagnitude < 1e-7f && swingVelocity.sqrMagnitude < 1e-7f && Mathf.Abs(stretch) < 1e-4f)
            {
                if (isBent) { mesh.vertices = rest; mesh.RecalculateBounds(); isBent = false; }
                swing = swingVelocity = Vector3.zero;
                stretch = stretchVelocity = 0f;
                return;
            }
            float radians = swing.magnitude;
            Vector3 turnAxis = radians > 1e-6f ? swing / radians : Vector3.forward;
            for (int i = 0; i < rest.Length; i++)
            {
                float w = weight[i];
                if (w <= 0f) { bent[i] = rest[i]; continue; }
                // Bend progressively: the tabs stay, the bottom turns the whole way and gives a little.
                Quaternion turn = Quaternion.AngleAxis(radians * w * Mathf.Rad2Deg, turnAxis);
                Vector3 arm = rest[i] - Pivot;
                arm += Vector3.Project(arm, hang) * (stretch * w);
                bent[i] = Pivot + turn * arm;
            }
            mesh.vertices = bent;
            mesh.RecalculateBounds();
            isBent = true;
        }
    }
}
