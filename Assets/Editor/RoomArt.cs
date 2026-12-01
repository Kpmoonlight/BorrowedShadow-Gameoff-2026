using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorrowedShadow.EditorTools
{
    /// <summary>
    /// The lived-in room look first made for Room 01, shared by every room:
    /// a wider room with side walls, a framed shadow stage (pilasters at x = +-8, a rail at y = 9),
    /// quieter side bays for each room's own furnishings, the calm palette, camera and light.
    /// <see cref="BedroomArt"/> adds Room 01's bedroom on top; <see cref="RoomFurnishings"/> does rooms 2-5.
    /// </summary>
    public static class RoomArt
    {
        public const string Materials = "Assets/Materials/Bedroom";
        public const int SceneryLayer = 8;
        public const float StageEdge = 8.18f;   // pilaster centre; the shadow stage is x = -8..8
        public const float BayInner = 8.36f;    // bays run from here to the side walls
        public const float BayOuter = 11.10f;

        /// <summary>What makes one room different from the next.</summary>
        public class Style
        {
            public string wall = "D7C3A9", bay = "C9B8A2", rug = "82949E";
            public bool wovenRug = true;
        }

        /// <summary>The shared materials, for each room's own furnishings.</summary>
        public class Kit
        {
            public Material wall, bayWall, floor, oak, walnut, blue, linen, quilt, sage, teal, brass, rust, rug, sky;
            public Material green, plum, clay, curtain, jute;
            public Transform decor;
        }

        // ---------- helpers ----------

        public static Material Paint(string name, Color color, string texture = null, float grain = 0.2f, string shaderName = "BorrowedShadow/Bedroom Paint")
        {
            if (!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder("Assets/Materials", "Bedroom");
            string path = Materials + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find(shaderName));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_MainTex")) mat.mainTexture = texture == null ? null :
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + texture + ".png");
            if (mat.HasProperty("_Grain")) mat.SetFloat("_Grain", grain);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Color Pigment(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }

        static readonly Dictionary<string, string> furnishingMeshes = new Dictionary<string, string>
        {
            { "Writing desk", "WritingDesk" },
            { "Stool cushion", "DeskStool" },
            { "Bedside cabinet", "BedsideChest" },
            { "Peg", "StoreroomLadder" },
            { "Wall shelf", "PreserveShelf" },
            { "Armchair seat", "ReadingChair" },
            { "Lamp foot", "StandardLamp" },
            { "Sideboard", "RadioSideboard" },
            { "Dresser base", "KitchenHutch" },
            { "Plant trunk", "KitchenPlant" },
            { "Stool seat", "FruitStool" },
            { "Hour hand", "KitchenClock" },
            { "Chest", "LinenChest" },
            { "Coat stand pole", "BentwoodCoatStand" },
            { "Framed sprig", "Herbarium" },
            { "Framed landscape", "Herbarium" },
        };

        static readonly Dictionary<string, string> roomJoinery = new Dictionary<string, string>
        {
            { "Stage pilaster", "StagePilaster" },
            { "Pilaster plinth", "PilasterPlinth" },
            { "Pilaster capital", "PilasterCapital" },
            { "Back skirting", "BackSkirting" },
            { "Side skirting", "SideSkirting" },
            { "Stage rail", "StageRail" },
        };

        // The hand-built display meshes include the small parts which the original scenes placed separately.
        static readonly HashSet<string> includedFurnishingParts = new HashSet<string>
        {
            "A closed book", "Apple", "Armchair arm", "Armchair back",
            "Big pot", "Bud", "Cabinet top", "Candle",
            "Candle holder", "Chair leg", "Chest top", "Clock face",
            "Clock rim", "Coat stand foot", "Coil hole", "Cup",
            "Cupboard door", "Cushion", "Desk leg", "Drawer apron",
            "Drawer front", "Drawer handle", "Drawer pull", "Dresser counter",
            "Dresser crown", "Dresser door", "Dresser shelf", "Dresser side",
            "Fiddle leaf", "Folded blanket", "Folded scarf", "Fruit bowl",
            "Hat", "Hat box", "Hat box lid", "Hat crown",
            "Hook", "Hung scarf", "Jar", "Jar lid",
            "Journal ribbon", "Knob", "Ladder rail", "Ladder rung",
            "Lamp base", "Lamp pole", "Lamp shade", "Lamp stem",
            "Linen lampshade", "Minute hand", "Open journal", "Pear",
            "Picture mount", "Plant leaf", "Plant stem", "Plate",
            "Radio", "Radio dial", "Radio grille", "Rope coil",
            "Shelf bracket", "Sideboard top", "Sprig bud", "Sprig leaf",
            "Sprig stem", "Stem", "Stoneware mug", "Stool leg",
            "Tea", "Terracotta pot", "Vase", "Woven basket",
        };

        static void DressPart(Transform group, GameObject part, MeshRenderer renderer)
        {
            if (!group.name.EndsWith(" furnishings", System.StringComparison.Ordinal)) return;
            string partName = part.name;
            if (includedFurnishingParts.Contains(partName))
            {
                renderer.enabled = false;
                return;
            }
            string folder;
            string id;
            if (furnishingMeshes.TryGetValue(partName, out id))
                folder = "Furnishings";
            else if (roomJoinery.TryGetValue(partName, out id))
                folder = "Illustrated";
            else
                return;

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Art/Models/{folder}/{id}.asset");
            var paint = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Bedroom/Illustrated furniture.mat");
            if (!mesh || !paint) throw new System.InvalidOperationException($"Missing mesh or furniture paint for {partName}.");
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer.sharedMaterial = paint;
            // Woodwork and wall prints use the dimensions of the original piece. Freestanding displays are in metres.
            if (folder == "Furnishings" && id != "Herbarium") part.transform.localScale = Vector3.one;
        }

        public static GameObject Part(Transform group, string name, PrimitiveType shape, Vector3 pos, Vector3 size, Material mat)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.layer = SceneryLayer;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(group, false);
            part.transform.localPosition = pos;
            part.transform.localScale = size;
            var r = part.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            DressPart(group, part, r);
            return part;
        }

        public static GameObject Box(Transform g, string name, float x, float y, float z, float w, float h, float d, Material mat) =>
            Part(g, name, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(w, h, d), mat);

        public static GameObject Oval(Transform g, string name, float x, float y, float z, float w, float h, float d, Material mat) =>
            Part(g, name, PrimitiveType.Sphere, new Vector3(x, y, z), new Vector3(w, h, d), mat);

        public static GameObject Tube(Transform g, string name, float x, float y, float z, float w, float h, float d, Material mat) =>
            Part(g, name, PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(w, h, d), mat);

        public static Transform Group(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing) Object.DestroyImmediate(existing.gameObject);
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>A pressed sprig in a walnut frame: wall art that can't be mistaken for a window.</summary>
        public static void Sprig(Kit k, float x, float y, float scale = 1f)
        {
            var g = k.decor;
            Box(g, "Framed sprig", x, y, -0.1f, 1.5f * scale, 1.9f * scale, 0.13f, k.walnut);
            Box(g, "Picture mount", x, y, -0.175f, 1.35f * scale, 1.74f * scale, 0.02f, k.linen);
            Box(g, "Sprig stem", x, y - 0.07f * scale, -0.19f, 0.028f, 1.05f * scale, 0.01f, k.walnut);
            for (int leaf = 0; leaf < 5; leaf++)
            {
                float side = leaf % 2 == 0 ? 1 : -1;
                var l = Oval(g, "Sprig leaf", x + side * 0.13f * scale, y + (-0.45f + leaf * 0.19f) * scale, -0.19f,
                    (0.27f - leaf * 0.025f) * scale, 0.105f * scale, 0.01f, k.sage);
                l.transform.localRotation = Quaternion.Euler(0, 0, side * 32f);
            }
            Oval(g, "Sprig bud", x, y + 0.52f * scale, -0.19f, 0.12f * scale, 0.15f * scale, 0.01f, k.rust);
        }

        // ---------- the shell ----------

        /// <summary>The kit of the last shell built (RoomFurnishings adds the side windows with it).</summary>
        public static Kit LastKit;

        public static Kit Shell(GameController game, Style style, string decorName)
        {
            var room = game.roomRoot;
            var env = game.windowGlass.transform.root;
            var k = new Kit { decor = Group(room, decorName) };
            LastKit = k;

            k.wall = Paint(style == null || style.wall == "D7C3A9" ? "Limewash" : "Limewash " + style.wall, Pigment(style.wall), "T_WallPlaster", 0.12f);
            k.wall.SetFloat("_Plaster", 1);
            k.wall.mainTextureScale = new Vector2(6, 3);
            k.bayWall = Paint(style.bay == "C9B8A2" ? "Limewash bay" : "Limewash bay " + style.bay, Pigment(style.bay), "T_WallPlaster", 0.12f);
            k.bayWall.SetFloat("_Plaster", 1);
            var paperPrint = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/T_MeadowBlockPrint.png");
            k.wall.SetTexture("_PaperPrint", paperPrint);
            k.bayWall.SetTexture("_PaperPrint", paperPrint);
            k.bayWall.mainTextureScale = new Vector2(0.74f, 3);
            k.floor = Paint("Oak boards", Pigment("AB835F"), "T_FloorBoards", 0.84f);
            k.floor.mainTextureScale = new Vector2(12, 6);
            k.oak = Paint("Honey ash", Pigment("B68E64"), "T_WoodLight", 0.45f);
            k.walnut = Paint("Walnut", Pigment("896A53"), "T_WoodDark", 0.42f);
            k.blue = Paint("Slate milk paint", Pigment("78909C"), "T_PaintBlue", 0.18f);
            k.linen = Paint("Natural linen", Pigment("E1CEAC"), "T_FabricCream", 0.20f);
            k.quilt = Paint("Blue quilt", Pigment("8295A6"), "T_FabricCream", 0.21f);
            k.sage = Paint("Sage", Pigment("7F967F"));
            k.teal = Paint("Woven turquoise", Pigment("398784"), "T_FabricCream");
            k.brass = Paint("Old brass", Pigment("CAAB72"));
            k.rust = Paint("Clay", Pigment("BA816E"));
            k.green = Paint("Sage milk paint", Pigment("8A9E86"), "T_PaintGreen", 0.18f);
            k.plum = Paint("Plum milk paint", Pigment("907C88"), "T_PaintPlum", 0.18f);
            k.clay = Paint("Clay milk paint", Pigment("B5806C"), "T_PaintRed", 0.18f);
            k.curtain = Paint("Dusk curtain", Pigment("737B98"), "T_Curtain", 0.25f);
            k.jute = Paint("Jute", Pigment("B9A07C"), "T_Rope", 0.4f);
            k.rug = Paint(style.rug == "82949E" ? "Dusk blue kilim" : "Kilim " + style.rug, Pigment(style.rug), "T_FabricCream");
            k.rug.SetFloat("_Woven", style.wovenRug ? 1 : 0);
            k.rug.SetFloat("_PaintedMesh", FurnitureModels.IllustratedMesh("Rug") ? 1 : 0);
            k.sky = Paint("Cloud valley", Pigment("A1C1D4"), shaderName: "BorrowedShadow/Sky Picture");

            // walls and floor, widened to make room for the side bays
            var back = env.Find("Wall");
            back.localScale = new Vector3(22.4f, 11.8f, 0.4f);   // the stage is 10 tall since 2026-12-02 (+1)
            back.localPosition = new Vector3(0, 5.9f, 0.2f);
            back.GetComponent<Renderer>().sharedMaterial = k.wall;
            var boards = env.Find("Floor");
            boards.localScale = new Vector3(22.4f, 0.2f, 12);
            boards.localPosition = new Vector3(0, -0.1f, -6);
            boards.GetComponent<Renderer>().sharedMaterial = k.floor;
            FurnitureModels.DressTrim(env.Find("Rug"), k.rug);
            env.Find("Rug").localPosition = new Vector3(0, 0.015f, -5.0f);
            env.Find("CrownMoulding").localPosition = new Vector3(0, 11.65f, -0.06f);
            env.Find("CrownMoulding").localScale = new Vector3(1.39f, 1, 1);
            FurnitureModels.DressTrim(env.Find("CrownMoulding"), k.walnut);

            // fairy lights hang from the stage rail, pilaster to pilaster
            var garland = env.GetComponentInChildren<StringLights>();
            garland.anchorsX = new[] { -StageEdge, -StageEdge / 2, 0, StageEdge / 2, StageEdge };
            garland.anchorY = 9.97f;
            garland.sag = 0.26f;
            garland.bulbSpacing = 0.62f;
            garland.haloSize = 0.3f;
            EditorUtility.SetDirty(garland);

            // furniture models wear the shared palette
            var substitutes = new Dictionary<string, Material> {
                {"M_WoodLight",k.oak},{"M_WoodDark",k.walnut},{"M_PaintBlue",k.blue},
                {"M_FabricRose",k.quilt},{"M_FabricCream",k.linen},{"M_BookRed",k.rust},
                {"M_BookTeal",k.sage},{"M_BookOchre",k.brass},{"M_Brass",k.brass},
                {"M_PaintGreen",k.green},{"M_PaintPlum",k.plum},{"M_PaintRed",k.clay},
                {"M_Curtain",k.curtain},{"M_Rope",k.jute},
            };
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.gameObject.name != "Model") continue;
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null && substitutes.TryGetValue(slots[i].name, out var value)) slots[i] = value;
                r.sharedMaterials = slots;
            }
            foreach (var f in room.GetComponentsInChildren<Furniture>())
                if (f.movable) Strap(f);

            // side walls, skirting, and the frame around the shadow stage
            var g = k.decor;
            for (int side = -1; side <= 1; side += 2)
            {
                Box(g, "Side wall", side * 11.19f, 5.89f, -5.9f, 0.18f, 11.8f, 12, k.wall);
                Box(g, "Side skirting", side * 11.05f, 0.16f, -5.9f, 0.10f, 0.32f, 12, k.walnut);
            }
            Box(g, "Back skirting", 0, 0.16f, -0.035f, 22.3f, 0.32f, 0.07f, k.walnut);
            // Shadows and the shadow kid live in x = -8..8, y = 0..9. Frame that stage so its edges read as walls,
            // not as shadows being cut off: a pilaster on each side, a rail on top, softer paint beyond.
            for (int side = -1; side <= 1; side += 2)
            {
                Box(g, "Stage pilaster", side * StageEdge, 5.83f, -0.08f, 0.36f, 11.66f, 0.16f, k.oak);
                Box(g, "Pilaster plinth", side * StageEdge, 0.30f, -0.10f, 0.46f, 0.60f, 0.20f, k.walnut);
                Box(g, "Pilaster capital", side * StageEdge, 10.10f, -0.10f, 0.46f, 0.20f, 0.20f, k.walnut);
                var bay = Part(g, "Bay wall", PrimitiveType.Quad, new Vector3(side * 9.73f, 5.95f, -0.004f), new Vector3(2.74f, 11.25f, 1), k.bayWall);
                bay.GetComponent<MeshRenderer>().receiveShadows = false;
            }
            Box(g, "Stage rail", 0, 10.06f, -0.045f, 16.0f, 0.10f, 0.09f, k.oak);

            // light, haze and the camera filter
            var sun = game.sun;
            // Dawn and morning as tuned for Room 01; noon and afternoon a touch lower so the pale walls never blow out.
            sun.lightIntensities = new[] { 0.80f, 0.85f, 0.78f, 0.78f, 0.70f };
            sun.lightColors = new[] { Pigment("FFF0D0"), Pigment("FFF2DB"), Pigment("FFF7E8"), Pigment("FFDFC0"), Pigment("EFC2AF") };
            sun.ambientColors = new[] { Pigment("827F92"), Pigment("828991"), Pigment("868F97"), Pigment("867F86"), Pigment("706F92") };
            sun.skyColors = new[] { Pigment("ABC2CE"), Pigment("B5CDD9"), Pigment("ADC9DC"), Pigment("BCABB7"), Pigment("777B9F") };
            sun.fillIntensity = 0.21f;
            EditorUtility.SetDirty(sun);
            var glow = game.cam.GetComponent<SoftGlow>();
            glow.threshold = 0.95f;   // only the window, the bulbs and the stars bloom
            glow.intensity = 0.24f;
            glow.saturation = 0.94f;
            glow.highlightTint = new Color(1.02f, 1, 0.96f, 0.27f);
            glow.whiteBalance = Color.white;
            glow.vignette = new Color(0.45f, 0.46f, 0.55f, 0.18f);
            EditorUtility.SetDirty(glow);
            var motes = env.GetComponent<DustMotes>();
            motes.count = 14;
            motes.size = 0.075f;
            motes.tint = new Color(1, 0.93f, 0.76f, 0.21f);
            EditorUtility.SetDirty(motes);

            // the whole room in view, with the wall preview on so shadows hidden behind furniture can be read
            game.previewOn = true;
            game.previewCamera.enabled = true;
            game.previewCamera.rect = new Rect(0.765f, 0.03f, 0.215f, 0.215f); // smaller and tucked in the corner, clear of the furniture
            game.roomCamPos = new Vector3(0, 6.65f, -17.25f);
            game.roomCamTarget = new Vector3(0, 3.75f, -1.2f);
            game.roomFov = 51;
            game.cam.transform.SetPositionAndRotation(game.roomCamPos, Quaternion.LookRotation(game.roomCamTarget - game.roomCamPos));
            game.cam.fieldOfView = game.roomFov;
            EditorUtility.SetDirty(game);
            return k;
        }

        /// <summary>A woven cloth loop on the front of every piece you can drag: "pick me up".</summary>
        static void Strap(Furniture furniture)
        {
            var loop = Group(furniture.transform, "Cloth handle");
            float depth = furniture.footprint.y / 2;
            float top = furniture.name == "Table" ? 1.53f : furniture.name == "Shelf" ? 1.8f : 0.85f;
            loop.localPosition = new Vector3(furniture.name == "Table" ? -0.68f : 0, top, -depth - 0.04f);
            loop.gameObject.layer = SceneryLayer;
            loop.gameObject.AddComponent<MeshFilter>().sharedMesh = FurnitureModels.IllustratedMesh("WovenHandle");
            var renderer = loop.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Bedroom/Illustrated furniture.mat");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
