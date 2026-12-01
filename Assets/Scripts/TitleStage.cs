using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// The title page's wall, rendered for real: the bedroom wallpaper (same material as the rooms) lit at dusk by
    /// the desk lamp, a spot light. Two invisible paper cut-outs, the title and the kid, stand between the lamp and
    /// the wall, so the shadows on the wall are thrown by the light: enlarged, leaning, soft at the edge.
    /// The desk, the props on it and the menu notes are drawn over it by the menu (TitleDesk, MainMenu).
    /// Everything is placed from the 1600 x 900 menu page, so it lines up with the 2D lamp and the notes.
    /// </summary>
    public class TitleStage : MonoBehaviour
    {
        const int Layer = 30;
        const float LightDepth = -4f, CardDepth = -3f;   // the lamp 4 m from the wall, the cut-outs 1 m in front of it

        Camera cam;
        Vector3 camBase;
        float unitsPerPagePixel;
        public bool Ready { get; private set; }

        public void Build(SunController sun)
        {
            if (sun != null)
            {
                if (sun.sunLight) sun.sunLight.enabled = false;
                if (sun.fillLight) sun.fillLight.enabled = false;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .45f, .50f);

            cam = new GameObject("Title camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.position = new Vector3(0f, 6.3f, -13f);
            cam.fieldOfView = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(19, 40, 38, 255);
            cam.cullingMask = 1 << Layer;
            cam.depth = 50;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 60f;
            camBase = cam.transform.position;

            // the back wall: the rooms' wallpaper material
            var wall = new GameObject("Title wall") { layer = Layer };
            wall.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "Title wall" };
            var v = new[] { new Vector3(-16, -4, 0), new Vector3(16, -4, 0), new Vector3(16, 16, 0), new Vector3(-16, 16, 0) };
            mesh.vertices = v;
            mesh.uv = new[] { new Vector2(-8, -2), new Vector2(8, -2), new Vector2(8, 8), new Vector2(-8, 8) };
            var limewash = new Color(.80f, .77f, .70f, 1f);
            mesh.colors = new[] { limewash, limewash, limewash, limewash };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.RecalculateBounds();
            wall.AddComponent<MeshFilter>().sharedMesh = mesh;
            var wr = wall.AddComponent<MeshRenderer>();
            wr.sharedMaterial = Resources.Load<Material>("Title/TitleWall");
            wr.receiveShadows = true;
            wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // from the menu page to the wall
            Vector3 lamp = OnPlane(new Vector2(150f, 470f), LightDepth);   // in front of the wall, low on the left (the lamp itself is not shown)
            Vector3 aim = OnPlane(new Vector2(700, 260), 0f);
            var page0 = OnPlane(new Vector2(800, 0), 0f);
            var page1 = OnPlane(new Vector2(800, 100), 0f);
            unitsPerPagePixel = Vector3.Distance(page0, page1) / 100f;

            var spot = new GameObject("Desk lamp").AddComponent<Light>();
            spot.transform.SetParent(transform, false);
            spot.transform.position = lamp;
            spot.transform.rotation = Quaternion.LookRotation(aim - lamp);
            spot.type = LightType.Spot;
            spot.color = new Color(1f, .85f, .66f);
            spot.intensity = 3.0f;
            spot.range = 18f;
            spot.spotAngle = 168f;
            spot.innerSpotAngle = 110f;
            spot.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = .82f;
            spot.shadowBias = .01f;
            spot.shadowNormalBias = 0f;
            spot.shadowNearPlane = .2f;
            spot.cullingMask = 1 << Layer;

            // the two cut-outs on the light's path to where their shadows should fall
            Card("Title cut-out", Resources.Load<Texture2D>("Title/title_card"), lamp, new Vector2(620, 255), 560f);
            Card("Kid cut-out", Resources.Load<Texture2D>("Title/kid_silhouette"), lamp, new Vector2(1010, 262), 300f);
            Ready = wr.sharedMaterial != null;
        }

        void Card(string name, Texture2D tex, Vector3 lamp, Vector2 shadowCentre, float shadowWidth)
        {
            if (tex == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.layer = Layer;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            Vector3 target = OnPlane(shadowCentre, 0f);
            float f = (CardDepth - LightDepth) / (0f - LightDepth);          // similar triangles: card / shadow
            go.transform.position = lamp + (target - lamp) * f;
            float w = shadowWidth * unitsPerPagePixel * f;
            go.transform.localScale = new Vector3(w, w * tex.height / tex.width, 1f);
            go.transform.rotation = Quaternion.Euler(0f, -8f, 0f);          // turned a little: the shadow leans
            var r = go.GetComponent<MeshRenderer>();
            var mat = new Material(Resources.Load<Shader>("CutoutCard")) { mainTexture = tex };
            mat.SetFloat("_Cutoff", .5f);
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

        /// <summary>The wall moves with the camera's tilt: page pixels the wall's foot has moved (negative = up).</summary>
        public void SetWallOffset(float dyPage)
        {
            if (cam != null) cam.transform.position = camBase + Vector3.up * (dyPage * unitsPerPagePixel);
        }

        /// <summary>The point on the plane z = depth under a point of the 1600 x 900 menu page.</summary>
        Vector3 OnPlane(Vector2 page, float depth)
        {
            float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            float ox = (Screen.width / scale - 1600f) / 2f, oy = (Screen.height / scale - 900f) / 2f;
            var screen = new Vector3((page.x + ox) * scale, Screen.height - (page.y + oy) * scale, 0f);
            Ray ray = cam.ScreenPointToRay(screen);
            float t = (depth - ray.origin.z) / ray.direction.z;
            return ray.origin + ray.direction * t;
        }
    }
}
