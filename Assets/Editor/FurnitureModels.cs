using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorrowedShadow.EditorTools
{
    /// <summary>
    /// Builds the furniture models from code (rounded boxes, cylinders, cloth) and puts them in place of the
    /// grey gameplay boxes. The boxes stay: they still define each wall shadow and take the mouse clicks,
    /// they are just no longer drawn. Every model stays inside its boxes, so what you see matches the shadow.
    ///
    /// UVs are in metres (1 texture tile = 1 m), so teammates paint tileable textures (Assets/Art/Textures)
    /// and every piece of furniture shares the same texel density. Meshes are saved to Assets/Art/Models/Generated.
    /// </summary>
    public static class FurnitureModels
    {
        public const string MeshDir = "Assets/Art/Models/Generated";

        public const string WoodLight = "WoodLight", WoodDark = "WoodDark", PaintBlue = "PaintBlue",
            PaintGreen = "PaintGreen", PaintPlum = "PaintPlum", PaintRed = "PaintRed", FabricCream = "FabricCream",
            FabricRose = "FabricRose", CurtainCloth = "Curtain", BookA = "BookA", BookB = "BookB", BookC = "BookC",
            Rope = "Rope", Brass = "Brass", ScreenPaper = "ScreenPaper", Rug = "Rug";

        static Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, (Mesh mesh, string[] keys)> cache = new Dictionary<string, (Mesh, string[])>();

        public static void Begin(Dictionary<string, Material> materials)
        {
            mats = materials;
            cache.Clear();
            if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
            if (!AssetDatabase.IsValidFolder("Assets/Art/Models")) AssetDatabase.CreateFolder("Assets/Art", "Models");
            if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/Art/Models", "Generated");
        }

        /// <summary>Swap the grey boxes of everything under a room root for modelled furniture.</summary>
        public static void Dress(Transform room)
        {
            foreach (Transform t in room)
            {
                // "Plank B", "Wardrobe B", "PullRope B": a second one of the same kind. Blinds are a curtain on the right.
                string kind = t.name.Split(' ')[0];
                if (kind == "Blinds") kind = "Curtain";
                if (kind == "BlindsRod") kind = "CurtainRod";
                switch (kind)
                {
                    case "Crate": Attach(t, "Crate", Crate); break;
                    case "Table": Attach(t, "Table", Table); break;
                    case "Shelf": Attach(t, "Bookshelf", Shelf); break;
                    case "Bed": Attach(t, "Bed", Bed); break;
                    case "Screen": Attach(t, "FoldingScreen", Screen); break;
                    case "Wardrobe": Attach(t, "Wardrobe", Wardrobe); break;
                    case "Cabinet": Attach(t, "TallCabinet", Cabinet); break;
                    case "Plank": Attach(t, "HangingPlank", Plank); break;
                    case "PullRope":
                        var rope = t.Find("Rope");
                        if (rope != null) Attach(rope, "PullRope", PullRope);
                        var ext = rope != null ? rope.Find("CordExt") : null;   // the cord's extra length up to the ceiling
                        if (ext != null) Attach(ext, "CordExtension", b => b.Cylinder(new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0.5f, 0f), 0.5f, 0.5f, Rope, 8, false));
                        break;
                    case "PullCord":
                        var cord = t.Find("Rope");
                        if (cord != null) Attach(cord, "PullCord", PullCord, false);
                        break;
                    case "Curtain": Attach(t, "Curtain", Curtain, false); break;
                    case "CurtainRod": Attach(t, "CurtainRod", Rod, false); break;
                }
            }
        }

        /// <summary>
        /// Scenery made from one rounded box (rug, wall moulding): modelled and textured like the furniture,
        /// but no gameplay box, so no wall shadow and no clicks.
        /// </summary>
        public static GameObject Decor(Transform parent, string id, Vector3 position, Vector3 size, float radius, string key,
            bool fitUV = false, bool castShadows = false)
        {
            var entry = Model(id, mb => mb.RoundedBox(Vector3.zero, size, radius, key, Quaternion.identity, fitUV));
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.AddComponent<MeshFilter>().sharedMesh = entry.mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = entry.keys.Select(k => mats.TryGetValue(k, out var m) ? m : null).ToArray();
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        const string IllustratedMaterial = "Assets/Materials/Bedroom/Illustrated furniture.mat";

        public static void WindowPart(Transform parent, string name, string meshId, Vector3 position, Vector3 scale, float yaw)
        {
            var go = new GameObject(name) { layer = 8 };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.AddComponent<MeshFilter>().sharedMesh = IllustratedMesh(meshId);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(IllustratedMaterial);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        public static void DressTrim(Transform trim, Material fallback)
        {
            var mesh = IllustratedMesh(trim.name);
            if (mesh) trim.GetComponent<MeshFilter>().sharedMesh = mesh;
            trim.GetComponent<MeshRenderer>().sharedMaterial = mesh && fallback.GetFloat("_PaintedMesh") < .5f
                ? AssetDatabase.LoadAssetAtPath<Material>(IllustratedMaterial) : fallback;
        }

        public static Mesh IllustratedMesh(string id) =>
            AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Art/Models/Illustrated/{id}.asset");

        static (Mesh mesh, string[] keys) Model(string id, System.Action<MeshBuilder> build)
        {
            if (!cache.TryGetValue(id, out var entry))
            {
                var painted = IllustratedMesh(id);
                if (painted != null)
                {
                    const string paintKey = "Illustrated furniture";
                    mats[paintKey] = AssetDatabase.LoadAssetAtPath<Material>(IllustratedMaterial);
                    entry = (painted, new[] { paintKey });
                }
                else
                {
                    var mb = new MeshBuilder();
                    build(mb);
                    entry = (SaveMesh(mb.ToMesh("SM_" + id)), mb.Keys);
                }
                cache[id] = entry;
            }

            return entry;
        }

        static void Attach(Transform parent, string id, System.Action<MeshBuilder> build, bool castShadows = true)
        {
            foreach (var r in parent.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;

            var entry = Model(id, build);
            var go = new GameObject("Model") { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = entry.mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = entry.keys.Select(k => mats.TryGetValue(k, out var m) ? m : null).ToArray();
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        static Mesh SaveMesh(Mesh m)
        {
            string path = $"{MeshDir}/{m.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(m, path);
                return m;
            }
            EditorUtility.CopySerialized(m, existing); // keep the asset (and its GUID) so scenes stay linked
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static Quaternion Rz(float deg) => Quaternion.Euler(0f, 0f, deg);

        // ------------------------------------------------------------------ models
        // Coordinates are in the furniture's own space: pivot on the floor, centred, +z toward the wall.

        static void Crate(MeshBuilder b) // box 1 x 1 x 1
        {
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
                b.RoundedBox(new Vector3(sx * 0.44f, 0.5f, sz * 0.44f), new Vector3(0.12f, 1f, 0.12f), 0.03f, WoodDark);
            for (int k = 0; k < 3; k++)
            {
                float y = 0.17f + k * 0.33f;
                foreach (int s in new[] { -1, 1 })
                {
                    b.RoundedBox(new Vector3(0f, y, s * 0.46f), new Vector3(0.78f, 0.3f, 0.06f), 0.025f, WoodLight);
                    b.RoundedBox(new Vector3(s * 0.46f, y, 0f), new Vector3(0.06f, 0.3f, 0.78f), 0.025f, WoodLight);
                }
                b.RoundedBox(new Vector3(0f, 0.965f, -0.3f + k * 0.3f), new Vector3(0.78f, 0.06f, 0.28f), 0.025f, WoodLight);
            }
            foreach (int s in new[] { -1, 1 })
                b.RoundedBox(new Vector3(0f, 0.5f, s * 0.485f), new Vector3(1.0f, 0.1f, 0.03f), 0.012f, WoodDark, Rz(45f));
        }

        static void Table(MeshBuilder b) // top 2.4 x 0.2 x 1.2 at y 1.4-1.6, legs 0.15 at (+-1.05, +-0.45)
        {
            b.RoundedBox(new Vector3(0f, 1.51f, 0f), new Vector3(2.4f, 0.18f, 1.2f), 0.06f, WoodLight);
            b.RoundedBox(new Vector3(0f, 1.4f, 0f), new Vector3(2.2f, 0.05f, 1.0f), 0.02f, WoodDark);
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                var foot = new Vector3(sx * 1.05f, 0f, sz * 0.45f);
                b.Cylinder(foot, foot + Vector3.up * 1.42f, 0.052f, 0.074f, WoodLight);
                b.Cylinder(foot, foot + Vector3.up * 0.06f, 0.06f, 0.058f, WoodDark);
            }
        }

        static void Shelf(MeshBuilder b) // 1.6 x 3.6 x 0.6
        {
            const float W = 1.6f, H = 3.6f, D = 0.6f;
            foreach (int s in new[] { -1, 1 })
                b.RoundedBox(new Vector3(s * 0.76f, H / 2, 0f), new Vector3(0.08f, H, D), 0.03f, PaintBlue);
            b.RoundedBox(new Vector3(0f, H - 0.04f, 0f), new Vector3(W, 0.08f, D), 0.03f, PaintBlue);
            b.RoundedBox(new Vector3(0f, 0.07f, -0.01f), new Vector3(W - 0.16f, 0.14f, D - 0.04f), 0.02f, PaintBlue);
            b.RoundedBox(new Vector3(0f, H / 2, 0.28f), new Vector3(W - 0.12f, H - 0.1f, 0.03f), 0.01f, PaintBlue);
            foreach (float y in new[] { 0.9f, 1.8f, 2.7f })
                b.RoundedBox(new Vector3(0f, y, 0f), new Vector3(W - 0.14f, 0.05f, D - 0.04f), 0.015f, PaintBlue);

            var rng = new System.Random(5);
            float R(float a, float c) => a + (float)rng.NextDouble() * (c - a);
            string[] covers = { BookA, BookB, BookC };
            var levels = new[] { (0.14f, 0.875f), (0.925f, 1.775f), (1.825f, 2.675f) };
            foreach (var (y0, y1) in levels)
            {
                float x = -0.68f;
                while (x < 0.6f)
                {
                    float bw = R(0.07f, 0.14f), bh = (y1 - y0) * R(0.6f, 0.86f), bd = R(0.34f, 0.44f);
                    string key = covers[rng.Next(3)];
                    if (rng.NextDouble() < 0.15 && x < 0.35f)
                    {
                        const float lean = 14f;
                        float rad = lean * Mathf.Deg2Rad;
                        var c = new Vector3(x + bw / 2 + bh * 0.5f * Mathf.Sin(rad), y0 + bh * 0.5f * Mathf.Cos(rad) + bw * 0.5f * Mathf.Sin(rad), -0.03f);
                        b.RoundedBox(c, new Vector3(bw, bh, bd), 0.012f, key, Rz(-lean));
                        x += bw + bh * Mathf.Sin(rad) + 0.01f;
                    }
                    else
                    {
                        b.RoundedBox(new Vector3(x + bw / 2, y0 + bh / 2, -0.03f), new Vector3(bw, bh, bd), 0.012f, key);
                        x += bw + R(0f, 0.015f);
                    }
                }
            }
            // top shelf: a jar and a little plant
            b.Cylinder(new Vector3(-0.35f, 2.725f, -0.02f), new Vector3(-0.35f, 3.0f, -0.02f), 0.12f, 0.1f, Brass);
            b.RoundedBox(new Vector3(-0.35f, 3.02f, -0.02f), new Vector3(0.15f, 0.05f, 0.15f), 0.022f, Brass);
            b.Cylinder(new Vector3(0.3f, 2.725f, -0.02f), new Vector3(0.3f, 2.86f, -0.02f), 0.085f, 0.105f, PaintRed);
            b.Cylinder(new Vector3(0.3f, 2.86f, -0.02f), new Vector3(0.33f, 3.3f, -0.02f), 0.012f, 0.009f, PaintGreen, 6, false);
            for (int k = 0; k < 5; k++)
            {
                float y = 2.95f + k * 0.08f;
                float side = k % 2 == 0 ? 1f : -1f;
                b.RoundedBox(new Vector3(0.31f + side * 0.06f, y, -0.02f), new Vector3(0.13f, 0.03f, 0.07f), 0.014f, PaintGreen, Rz(side * 25f));
            }
        }

        static void Bed(MeshBuilder b) // frame 4 x 0.6 x 2.2, headboard 0.2 x 1.1 at x = 1.9
        {
            b.RoundedBox(new Vector3(0f, 0.22f, 0f), new Vector3(3.8f, 0.24f, 2.2f), 0.05f, WoodDark);
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                var foot = new Vector3(sx * 1.8f, 0f, sz * 0.95f);
                b.Cylinder(foot, foot + Vector3.up * 0.12f, 0.06f, 0.07f, WoodDark);
            }
            b.RoundedBox(new Vector3(-1.93f, 0.33f, 0f), new Vector3(0.14f, 0.54f, 2.2f), 0.05f, WoodDark);
            b.RoundedBox(new Vector3(0.05f, 0.44f, 0f), new Vector3(3.62f, 0.2f, 2.04f), 0.08f, FabricCream);
            b.RoundedBox(new Vector3(-0.55f, 0.565f, 0f), new Vector3(2.6f, 0.06f, 2.12f), 0.028f, FabricRose);
            b.Cylinder(new Vector3(0.75f, 0.555f, -1.06f), new Vector3(0.75f, 0.555f, 1.06f), 0.045f, 0.045f, FabricRose);
            b.RoundedBox(new Vector3(1.35f, 0.64f, 0f), new Vector3(0.6f, 0.16f, 1.4f), 0.075f, FabricCream);
            b.RoundedBox(new Vector3(1.9f, 0.53f, 0f), new Vector3(0.16f, 1.06f, 2.2f), 0.06f, WoodDark);
            b.Cylinder(new Vector3(1.9f, 1.04f, -1.1f), new Vector3(1.9f, 1.04f, 1.1f), 0.055f, 0.055f, WoodLight);
        }

        static void Screen(MeshBuilder b) // 1.6 x 4.1 x 0.4: four panels in a zigzag
        {
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0f, k % 2 == 0 ? 18f : -18f, 0f);
                var c = new Vector3(-0.6f + k * 0.4f, 2.05f, 0f);
                void P(Vector3 local, Vector3 size, float r, string key, bool fit = false) =>
                    b.RoundedBox(c + q * local, size, r, key, q, fit);
                P(new Vector3(-0.18f, 0f, 0f), new Vector3(0.04f, 4.06f, 0.05f), 0.015f, WoodDark);
                P(new Vector3(0.18f, 0f, 0f), new Vector3(0.04f, 4.06f, 0.05f), 0.015f, WoodDark);
                P(new Vector3(0f, 2.0f, 0f), new Vector3(0.4f, 0.05f, 0.05f), 0.015f, WoodDark);
                P(new Vector3(0f, -1.98f, 0f), new Vector3(0.4f, 0.08f, 0.05f), 0.015f, WoodDark);
                P(new Vector3(0f, 0.02f, 0f), new Vector3(0.32f, 3.9f, 0.02f), 0.006f, ScreenPaper, true);
                P(new Vector3(-0.12f, -2.03f, 0f), new Vector3(0.06f, 0.04f, 0.16f), 0.015f, WoodDark);
                P(new Vector3(0.12f, -2.03f, 0f), new Vector3(0.06f, 0.04f, 0.16f), 0.015f, WoodDark);
            }
        }

        static void Wardrobe(MeshBuilder b) // 1.6 x 4.2 x 0.8
        {
            b.RoundedBox(new Vector3(0f, 2.1f, 0.02f), new Vector3(1.5f, 3.9f, 0.72f), 0.05f, PaintGreen);
            b.RoundedBox(new Vector3(0f, 0.075f, 0f), new Vector3(1.6f, 0.15f, 0.8f), 0.04f, WoodDark);
            b.RoundedBox(new Vector3(0f, 4.125f, 0f), new Vector3(1.6f, 0.15f, 0.8f), 0.04f, WoodDark);
            foreach (int s in new[] { -1, 1 })
            {
                b.RoundedBox(new Vector3(s * 0.37f, 2.1f, -0.36f), new Vector3(0.72f, 3.72f, 0.05f), 0.02f, PaintGreen);
                b.RoundedBox(new Vector3(s * 0.37f, 2.35f, -0.39f), new Vector3(0.52f, 2.4f, 0.02f), 0.008f, WoodLight);
                b.RoundedBox(new Vector3(s * 0.37f, 0.75f, -0.39f), new Vector3(0.52f, 0.6f, 0.02f), 0.008f, WoodLight);
                b.RoundedBox(new Vector3(s * 0.07f, 2.1f, -0.41f), new Vector3(0.07f, 0.07f, 0.06f), 0.03f, Brass);
            }
        }

        static void Cabinet(MeshBuilder b) // 1.2 x 3.5 x 0.5
        {
            b.RoundedBox(new Vector3(0f, 1.76f, 0.02f), new Vector3(1.12f, 3.32f, 0.44f), 0.04f, PaintPlum);
            b.RoundedBox(new Vector3(0f, 0.05f, 0f), new Vector3(1.2f, 0.1f, 0.5f), 0.03f, WoodDark);
            b.RoundedBox(new Vector3(0f, 3.46f, 0f), new Vector3(1.2f, 0.08f, 0.5f), 0.03f, WoodDark);
            const float drawerH = 0.624f, gap = 0.04f;
            for (int k = 0; k < 5; k++)
            {
                float y = 0.12f + k * (drawerH + gap) + drawerH / 2;
                b.RoundedBox(new Vector3(0f, y, -0.215f), new Vector3(1.04f, drawerH, 0.05f), 0.02f, PaintPlum);
                b.RoundedBox(new Vector3(0f, y + 0.08f, -0.25f), new Vector3(0.2f, 0.035f, 0.035f), 0.015f, Brass);
                b.Cylinder(new Vector3(0f, y + 0.065f, -0.255f), new Vector3(0f, y - 0.07f, -0.255f), 0.01f, 0.03f, PaintRed, 8);
            }
        }

        static void Plank(MeshBuilder b) // board 2.2 x 0.15 x 0.8, cords at x = +-0.95
        {
            b.RoundedBox(new Vector3(0f, 0.075f, 0f), new Vector3(2.2f, 0.13f, 0.8f), 0.04f, WoodLight);
            foreach (int s in new[] { -1, 1 })
            {
                b.Cylinder(new Vector3(s * 0.95f, 0.13f, 0f), new Vector3(s * 0.95f, 6.15f, 0f), 0.02f, 0.02f, Rope, 8, false);
                b.RoundedBox(new Vector3(s * 0.95f, 0.17f, 0f), new Vector3(0.07f, 0.07f, 0.07f), 0.034f, Rope);
            }
        }

        static void PullRope(MeshBuilder b) // in the moving "Rope" space: handle 0.22 x 0.4 at the bottom, cord above
        {
            b.RoundedBox(new Vector3(0f, 0.26f, 0f), new Vector3(0.16f, 0.24f, 0.16f), 0.075f, PaintRed);
            b.Cylinder(new Vector3(0f, 0.36f, 0f), new Vector3(0f, 0.41f, 0f), 0.05f, 0.04f, WoodDark);
            b.Cylinder(new Vector3(0f, 0.12f, 0f), new Vector3(0f, 0.15f, 0f), 0.045f, 0.045f, Rope);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.03f;
                b.Cylinder(new Vector3(0f, 0.13f, 0f) + o, new Vector3(0f, 0.0f, 0f) + o * 1.7f, 0.01f, 0.008f, Rope, 5, false);
            }
            b.Cylinder(new Vector3(0f, 0.41f, 0f), new Vector3(0f, 6.4f, 0f), 0.02f, 0.02f, Rope, 8, false);
        }

        static void PullCord(MeshBuilder b) // the pull rope's handle on a short cord (PrototypeBuilder.CordLength)
        {
            b.RoundedBox(new Vector3(0f, 0.26f, 0f), new Vector3(0.16f, 0.24f, 0.16f), 0.075f, PaintRed);
            b.Cylinder(new Vector3(0f, 0.36f, 0f), new Vector3(0f, 0.41f, 0f), 0.05f, 0.04f, WoodDark);
            b.Cylinder(new Vector3(0f, 0.12f, 0f), new Vector3(0f, 0.15f, 0f), 0.045f, 0.045f, Rope);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.03f;
                b.Cylinder(new Vector3(0f, 0.13f, 0f) + o, new Vector3(0f, 0.0f, 0f) + o * 1.7f, 0.01f, 0.008f, Rope, 5, false);
            }
            b.Cylinder(new Vector3(0f, 0.41f, 0f), new Vector3(0f, 2.0f, 0f), 0.02f, 0.02f, Rope, 8, false);
        }

        static void Curtain(MeshBuilder b) => b.Cloth(CurtainCloth, 8, 0.9f, 8f, 8.4f);

        static void Rod(MeshBuilder b) =>
            b.Cylinder(new Vector3(0f, 0f, -0.5f), new Vector3(0f, 0f, 0.5f), 0.5f, 0.5f, Brass, 12);

        // ------------------------------------------------------------------ mesh builder

        class MeshBuilder
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<string> keys = new List<string>();
            readonly List<List<int>> tris = new List<List<int>>();

            public string[] Keys => keys.ToArray();

            List<int> Sub(string key)
            {
                int i = keys.IndexOf(key);
                if (i < 0) { keys.Add(key); tris.Add(new List<int>()); i = keys.Count - 1; }
                return tris[i];
            }

            int Vert(Vector3 p, Vector3 nn, Vector2 t)
            {
                v.Add(p); n.Add(nn); uv.Add(t);
                return v.Count - 1;
            }

            /// <summary>Adds a triangle, winding it so its front face points along its vertex normals.</summary>
            void Tri(List<int> t, int a, int b, int c)
            {
                Vector3 face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (face.sqrMagnitude < 1e-14f) return;
                if (Vector3.Dot(face, n[a] + n[b] + n[c]) < 0f) { t.Add(a); t.Add(c); t.Add(b); }
                else { t.Add(a); t.Add(b); t.Add(c); }
            }

            void Grid(List<int> t, int start, int nu, int nv)
            {
                for (int j = 0; j < nv - 1; j++)
                for (int i = 0; i < nu - 1; i++)
                {
                    int a = start + j * nu + i;
                    Tri(t, a, a + 1, a + nu + 1);
                    Tri(t, a, a + nu + 1, a + nu);
                }
            }

            static float[] Coords(float half, float inner, float r, int bands)
            {
                var list = new List<float>();
                for (int k = bands; k >= 1; k--) list.Add(-(inner + r * Mathf.Tan(k / (float)bands * Mathf.PI / 4f)));
                list.Add(-inner);
                list.Add(inner);
                for (int k = 1; k <= bands; k++) list.Add(inner + r * Mathf.Tan(k / (float)bands * Mathf.PI / 4f));
                return list.ToArray();
            }

            /// <summary>
            /// A box with rounded edges and corners. UVs in metres, texture-u along the longer side of each face
            /// (so wood grain follows the plank). fitUV maps each face 0..1 instead (one painted picture per face).
            /// </summary>
            public void RoundedBox(Vector3 c, Vector3 size, float r, string key, Quaternion rot = default, bool fitUV = false, int bands = 2)
            {
                // default(Quaternion) is all zeros (and == would not catch it), so test the components
                if (rot.x == 0f && rot.y == 0f && rot.z == 0f && rot.w == 0f) rot = Quaternion.identity;
                Vector3 h = size * 0.5f;
                r = Mathf.Clamp(r, 0.001f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.96f);
                Vector3 inner = h - Vector3.one * r;
                var t = Sub(key);

                for (int a = 0; a < 3; a++)
                foreach (int s in new[] { 1, -1 })
                {
                    int ua = (a + 1) % 3, va = (a + 2) % 3;
                    float[] cu = Coords(h[ua], inner[ua], r, bands), cv = Coords(h[va], inner[va], r, bands);
                    bool swap = size[va] > size[ua];
                    int start = v.Count;
                    foreach (float qv in cv)
                    foreach (float qu in cu)
                    {
                        var p = Vector3.zero;
                        p[a] = s * h[a];
                        p[ua] = qu;
                        p[va] = qv;
                        var ci = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                        Vector3 nn = (p - ci).normalized;
                        Vector3 pos = ci + nn * r;
                        Vector2 tex;
                        if (fitUV)
                            tex = new Vector2((p[ua] + h[ua]) / size[ua], (p[va] + h[va]) / size[va]);
                        else
                        {
                            float U = c[ua] + p[ua], V = c[va] + p[va];
                            tex = swap ? new Vector2(V, U) : new Vector2(U, V);
                        }
                        if (fitUV && ua == 1) tex = new Vector2(tex.y, tex.x); // keep the picture upright
                        if (fitUV && a == 1) tex = new Vector2((p.x + h.x) / size.x, (p.z + h.z) / size.z); // top: u = x, v = toward the wall
                        Vert(c + rot * pos, rot * nn, tex);
                    }
                    Grid(t, start, cu.Length, cv.Length);
                }
            }

            /// <summary>A (tapered) cylinder from a to b. UV u runs along the length, v around it, in metres.</summary>
            public void Cylinder(Vector3 a, Vector3 b, float ra, float rb, string key, int seg = 14, bool caps = true)
            {
                Vector3 axis = b - a;
                float len = axis.magnitude;
                Vector3 dir = axis / len;
                Vector3 s1 = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 s2 = Vector3.Cross(dir, s1);
                float slope = (ra - rb) / len;
                float circ = 2f * Mathf.PI * Mathf.Max(ra, rb);
                var t = Sub(key);
                int start = v.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float ang = i / (float)seg * Mathf.PI * 2f;
                    Vector3 radial = Mathf.Cos(ang) * s1 + Mathf.Sin(ang) * s2;
                    Vector3 nn = (radial + dir * slope).normalized;
                    Vert(a + radial * ra, nn, new Vector2(0f, i / (float)seg * circ));
                    Vert(b + radial * rb, nn, new Vector2(len, i / (float)seg * circ));
                }
                for (int i = 0; i < seg; i++)
                {
                    int k = start + i * 2;
                    Tri(t, k, k + 1, k + 3);
                    Tri(t, k, k + 3, k + 2);
                }
                if (!caps) return;
                foreach (var (center, radius, nrm) in new[] { (a, ra, -dir), (b, rb, dir) })
                {
                    int mid = Vert(center, nrm, Vector2.zero);
                    int ring = v.Count;
                    for (int i = 0; i <= seg; i++)
                    {
                        float ang = i / (float)seg * Mathf.PI * 2f;
                        Vector3 radial = Mathf.Cos(ang) * s1 + Mathf.Sin(ang) * s2;
                        Vert(center + radial * radius, nrm, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius);
                    }
                    for (int i = 0; i < seg; i++) Tri(t, mid, ring + i, ring + i + 1);
                }
            }

            /// <summary>
            /// Hanging cloth in a unit box (x = thickness, y = height, z = width), both sides, with vertical folds.
            /// The object's scale gives it its real size, so squashing it (curtain drawn aside) bunches the folds.
            /// </summary>
            public void Cloth(string key, int folds, float amplitude, float metresWide, float metresTall)
            {
                const int nz = 96, ny = 24;
                var t = Sub(key);
                foreach (int side in new[] { 1, -1 })
                {
                    int start = v.Count;
                    for (int j = 0; j <= ny; j++)
                    {
                        float y = -0.5f + j / (float)ny;
                        float hem = j == 0 ? 1.25f : 1f; // the hem flares a little
                        for (int i = 0; i <= nz; i++)
                        {
                            float z = -0.5f + i / (float)nz;
                            float ph = 2f * Mathf.PI * folds * (z + 0.5f);
                            float x = amplitude * hem * Mathf.Sin(ph) + side * 0.12f;
                            float dxdz = amplitude * hem * 2f * Mathf.PI * folds * Mathf.Cos(ph);
                            Vector3 nn = new Vector3(1f, 0f, -dxdz).normalized * side;
                            Vert(new Vector3(x, y, z), nn, new Vector2((z + 0.5f) * metresWide, (y + 0.5f) * metresTall));
                        }
                    }
                    Grid(t, start, nz + 1, ny + 1);
                }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.subMeshCount = tris.Count;
                for (int i = 0; i < tris.Count; i++) m.SetTriangles(tris[i], i);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }
    }
}
