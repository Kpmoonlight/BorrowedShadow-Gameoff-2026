using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorrowedShadow.EditorTools
{
    /// <summary>
    /// Builds every prototype room from code, so the rooms are reproducible.
    /// Menu: 借影子 / 重建原型场景, 借影子 / 打包 Windows.
    /// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod BorrowedShadow.EditorTools.PrototypeBuilder.BuildSceneAndPlayer
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Every room in play order. Room 1..5 teach the ideas; 6..20 combine them, a little harder each time.</summary>
        internal static readonly string[] RoomPaths = BuildRoomPaths(20);

        static string[] BuildRoomPaths(int count)
        {
            var paths = new string[count];
            for (int i = 0; i < count; i++) paths[i] = $"Assets/Scenes/Room{i + 1:00}.unity";
            return paths;
        }
        const string MenuPath = "Assets/Scenes/Menu.unity";
        const string PlayerPath = "Builds/Windows/BorrowedShadow.exe";

        static AudioClip Music(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Music/7T - {name} - PuzzleGameShift GJ26.mp3");

        static string[] AllScenes()
        {
            var all = new string[RoomPaths.Length + 1];
            all[0] = MenuPath;
            RoomPaths.CopyTo(all, 1);
            return all;
        }
        // Room contents live on their own layer so the wall preview camera can look straight through them.
        const int RoomLayer = 8;

        class Mats
        {
            public Material wall, floor, crate, table, shelf, board, bed, bedHead, pillow, rope, handle, plank;
            public Material screen, wardrobe, cabinet, curtain;
            public Material shadow, player, eye, glass, frame, mote;
            public Material fxSoftEdge, fxHalo, fxMote, fxBulb, fxWire, fxStar;
        }

        class RoomCtx
        {
            public Mats m;
            public Transform room;
            public GameController controller;
            public SunController sun;
        }

        public static void BuildSceneAndPlayer()
        {
            BuildScene();
            BuildWindows();
        }

        [MenuItem("Borrowed Shadow/Rebuild All Scenes")]
        public static void BuildScene()
        {
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets", "Scenes");
            var m = LoadMats();
            FurnitureModels.Begin(ModelMaterials());

            BuildMenu(m);
            BuildRoom01(m);
            BuildRoom02(m);
            BuildRoom03(m);
            BuildRoom04(m);
            BuildRoom05(m);
            BuildRooms6To15(m);

            var paths = AllScenes();
            var scenes = new EditorBuildSettingsScene[paths.Length];
            for (int i = 0; i < paths.Length; i++) scenes[i] = new EditorBuildSettingsScene(paths[i], true);
            EditorBuildSettings.scenes = scenes;

            PlayerSettings.productName = "BorrowedShadow";
            PlayerSettings.companyName = "Prototype";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            AssetDatabase.SaveAssets();
            ExportLayout();
            EditorSceneManager.OpenScene(MenuPath);
        }

        // ---------- layout export (feeds the line-art generator in LineArt/) ----------

        [System.Serializable] class LayoutBox
        {
            public string group;      // top-level object under Room (Crate, Table, PullRope, Curtain...)
            public string part;       // the renderer's own name (Top, LegBL, Handle...)
            public string display;    // Chinese furniture name, if it is furniture
            public bool furniture, movable, caster, solid;
            public Vector3 center, size;
            public Color color;
        }

        [System.Serializable] class LayoutRoom
        {
            public string scene, title, goal;
            public Vector3 camPos, camTarget, wallCamPos;
            public float camFov, wallFov;
            public Rect window;
            public Vector3 playerStart;
            public int sunStage, minStage, maxStage;
            public string lockedReason;
            public System.Collections.Generic.List<LayoutBox> boxes = new System.Collections.Generic.List<LayoutBox>();
        }

        [System.Serializable] class Layout
        {
            public System.Collections.Generic.List<LayoutRoom> rooms = new System.Collections.Generic.List<LayoutRoom>();
        }

        static bool IsModel(Transform t, Transform stop)
        {
            for (; t != null && t != stop; t = t.parent)
                if (t.name == "Model") return true;
            return false;
        }

        static Bounds WorldBounds(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return r.bounds;
            Bounds lb = mf.sharedMesh.bounds;
            var world = new Bounds(r.transform.TransformPoint(lb.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                world.Encapsulate(r.transform.TransformPoint(corner));
            }
            return world;
        }

        /// <summary>Writes every room's camera, window and box geometry to LineArt/layout.json.</summary>
        [MenuItem("Borrowed Shadow/Export Room Layout (line art)")]
        public static void ExportLayout()
        {
            var layout = new Layout();
            foreach (var path in RoomPaths)
            {
                EditorSceneManager.OpenScene(path);
                var game = GameObject.Find("Game");
                var gc = game.GetComponent<GameController>();
                var sun = game.GetComponent<SunController>();
                var room = new LayoutRoom
                {
                    scene = System.IO.Path.GetFileNameWithoutExtension(path),
                    title = gc.roomTitle,
                    goal = gc.goalText,
                    camPos = gc.roomCamPos,
                    camTarget = gc.roomCamTarget,
                    camFov = gc.roomFov,
                    wallCamPos = gc.wallCamPos,
                    wallFov = gc.wallFov,
                    window = gc.windowRect,
                    playerStart = gc.player.transform.position,
                    sunStage = sun.stage,
                    minStage = sun.minStage,
                    maxStage = sun.maxStage,
                    lockedReason = sun.lockedReason,
                };
                foreach (var r in gc.roomRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (IsModel(r.transform, gc.roomRoot)) continue;
                    Transform top = r.transform;
                    while (top.parent != gc.roomRoot) top = top.parent;
                    var f = r.GetComponentInParent<global::BorrowedShadow.Furniture>();
                    var caster = r.GetComponent<ShadowCaster>();
                    Bounds b = WorldBounds(r);
                    room.boxes.Add(new LayoutBox
                    {
                        group = top.name,
                        part = r.name,
                        display = f != null ? f.displayName : "",
                        furniture = f != null,
                        movable = f != null && f.movable,
                        caster = caster != null,
                        solid = caster != null && caster.solid,
                        center = b.center,
                        size = b.size,
                        color = r.sharedMaterial != null ? r.sharedMaterial.color : Color.gray,
                    });
                }
                layout.rooms.Add(room);
            }
            string outDir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "LineArt");
            System.IO.Directory.CreateDirectory(outDir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "layout.json"), JsonUtility.ToJson(layout, true));
            Debug.Log("[BUILD] Layout exported to " + outDir);
        }

        // ---------- Main menu: a quiet room, the sun drifting across the sky ----------

        static void BuildMenu(Mats m)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            var camPos = new Vector3(0f, 7.2f, -15f);
            cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(new Vector3(0f, 3.6f, -2.5f) - camPos));
            cam.fieldOfView = 55f;

            var sunGo = new GameObject("Sun");
            var sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.shadows = LightShadows.Soft;
            sunLight.shadowStrength = 0.8f;

            var env = new GameObject("Environment").transform;
            Box(env, "Floor", new Vector3(0f, -0.1f, -4.75f), new Vector3(16f, 0.2f, 9.5f), m.floor);
            var wall = Box(env, "Wall", new Vector3(0f, 4.5f, 0.2f), new Vector3(16f, 9f, 0.4f), m.wall);
            wall.GetComponent<MeshRenderer>().receiveShadows = false;
            var windowCenter = new Vector3(6.1f, 4.5f, 0f); // below the (wider, English) title
            Quad(env, "WindowFrame", windowCenter + new Vector3(0, 0, -0.008f), new Vector2(1.45f, 1.45f), m.frame);
            Quad(env, "WindowGlass", windowCenter + new Vector3(0, 0, -0.014f), new Vector2(1.2f, 1.2f), m.glass);
            Quad(env, "MullionV", windowCenter + new Vector3(0, 0, -0.02f), new Vector2(0.06f, 1.2f), m.frame);
            Quad(env, "MullionH", windowCenter + new Vector3(0, 0, -0.02f), new Vector2(1.2f, 0.06f), m.frame);
            var motes = env.gameObject.AddComponent<DustMotes>();
            motes.material = m.fxMote;

            // furniture kept to the sides, so the menu sits in the middle and the shadows sweep behind it
            var room = new GameObject("Room").transform;
            // a little away from the wall, so their shadows visibly slide sideways as the sun moves
            AddShelf(room, m, new Vector3(-5.4f, 0f, -2.4f));
            var crate = Furniture(room, "Crate", "Crate", new Vector3(-3.2f, 0f, -3.6f), new Vector2(1f, 1f), true);
            Part(crate, "Box", new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f), m.crate);
            var wardrobe = Furniture(room, "Wardrobe", "Wardrobe", new Vector3(5.0f, 0f, -2.6f), new Vector2(1.6f, 0.8f), false);
            Part(wardrobe, "Body", new Vector3(0f, 2.1f, 0f), new Vector3(1.6f, 4.2f, 0.8f), m.wardrobe);
            AddTable(room, m, new Vector3(2.8f, 0f, -4.4f));

            var game = new GameObject("Game");
            var sun = game.AddComponent<SunController>();
            sun.sunLight = sunLight;
            sun.skyCameras = new[] { cam };
            sun.stage = 4;
            sun.turnSharpness = 0.9f; // slow, so the shadows glide

            var wallGo = new GameObject("ShadowWall");
            var shadowWall = wallGo.AddComponent<ShadowWall>();
            shadowWall.sun = sun;
            shadowWall.roomRoot = room;
            shadowWall.shadowMaterial = m.shadow;
            shadowWall.softEdgeMaterial = m.fxSoftEdge;
            shadowWall.wallRect = new Rect(-8f, 0f, 16f, 9f);

            // the shadow, waiting at the foot of the wall
            var kid = new GameObject("ShadowKid").transform;
            kid.position = new Vector3(-7.2f, 0.47f, -0.06f);
            DressShadowSpirit(kid, m);

            var menu = game.AddComponent<MainMenu>();
            menu.sun = sun;
            menu.titleIllustration = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/EveningRoom.png");
            menu.thumbnails = new Texture2D[RoomPaths.Length];
            for (int i = 0; i < RoomPaths.Length; i++)
                menu.thumbnails[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/UI/LevelThumbs/room{i + 1:00}.png");

            AddCozy(m, cam, sunLight, sun, env, windowCenter, new Rect(windowCenter.x - 0.6f, windowCenter.y - 0.6f, 1.2f, 1.2f));

            var cue = game.AddComponent<MusicCue>();
            cue.clips = new[] { Music("Intro") };
            cue.loopSingle = true;

            Save(MenuPath);
        }

        // ---------- Room 01: stairs of shadows ----------

        static void BuildRoom01(Mats m)
        {
            var ctx = NewRoom(m, "Room 1 · Shadow Steps", "Goal: reach the lifted corner of the shadow",
                new Vector3(5.4f, 5.0f, 0f), 2, "Room02", "room01");
            var room = ctx.room;

            var crate = Furniture(room, "Crate", "Crate", new Vector3(-6f, 0f, -2f), new Vector2(1f, 1f), true);
            Part(crate, "Box", new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f), m.crate);

            AddTable(room, m, new Vector3(-1.5f, 0f, -5f));
            AddShelf(room, m, new Vector3(2f, 0f, -6.5f));

            var bed = Furniture(room, "Bed", "Bed", new Vector3(5.6f, 0f, -1.2f), new Vector2(4f, 2.2f), false);
            Part(bed, "Frame", new Vector3(0f, 0.3f, 0f), new Vector3(4f, 0.6f, 2.2f), m.bed);
            Part(bed, "Headboard", new Vector3(1.9f, 0.55f, 0f), new Vector3(0.2f, 1.1f, 2.2f), m.bedHead);
            Part(bed, "Pillow", new Vector3(1.35f, 0.68f, 0f), new Vector3(0.6f, 0.16f, 1.4f), m.pillow, cast: false);

            Save(RoomPaths[0]);
        }

        // Rooms 02-15: PrototypeBuilder.Levels.cs (redesigned 2026-11-30, ArtSource/Levels/level_plan.md).

        /// <summary>A pull rope hanging from above at (x, z); handleY is the bottom of its handle.</summary>
        /// <summary>Where every rope's cord ends at the top (above the room's top beam, out of sight).</summary>
        const float CordCeiling = 11f;

        static Mechanism AddRope(Transform room, Mats m, Vector3 pos, float handleY)
        {
            var ropeGo = new GameObject("PullRope") { layer = RoomLayer };
            ropeGo.transform.SetParent(room, false);
            ropeGo.transform.position = pos;
            var ropeRoot = new GameObject("Rope") { layer = RoomLayer }.transform;
            ropeRoot.SetParent(ropeGo.transform, false);
            ropeRoot.localPosition = new Vector3(0f, handleY, 0f);
            var handle = Part(ropeRoot, "Handle", new Vector3(0f, 0.2f, 0f), new Vector3(0.22f, 0.4f, 0.22f), m.handle,
                solid: false);
            Part(ropeRoot, "Cord", new Vector3(0f, 3.4f, 0f), new Vector3(0.04f, 6f, 0.04f), m.rope, solid: false);
            // A rope hung low (behind a bookshelf) still has to reach the ceiling, or its top floats in the air.
            float cordTop = pos.y + handleY + 6.4f;
            if (cordTop < CordCeiling)
            {
                float extra = CordCeiling - cordTop;
                Part(ropeRoot, "CordExt", new Vector3(0f, 6.4f + extra / 2f, 0f), new Vector3(0.04f, extra, 0.04f), m.rope, solid: false);
            }

            var mech = ropeGo.AddComponent<Mechanism>();
            var rope = ropeGo.AddComponent<PullRope>();
            rope.ropeRoot = ropeRoot;
            rope.handleCaster = handle.GetComponent<ShadowCaster>();
            rope.mechanism = mech;
            return mech;
        }

        /// <summary>Scenery that casts no shadow of either kind and never blocks the mouse.</summary>
        static GameObject Decor(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = RoomLayer;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static void AddTable(Transform room, Mats m, Vector3 pos)
        {
            var table = Furniture(room, "Table", "Table", pos, new Vector2(2.4f, 1.2f), true);
            Part(table, "Top", new Vector3(0f, 1.5f, 0f), new Vector3(2.4f, 0.2f, 1.2f), m.table);
            Part(table, "LegBL", new Vector3(-1.05f, 0.7f, 0.45f), new Vector3(0.15f, 1.4f, 0.15f), m.table);
            Part(table, "LegBR", new Vector3(1.05f, 0.7f, 0.45f), new Vector3(0.15f, 1.4f, 0.15f), m.table);
            Part(table, "LegFL", new Vector3(-1.05f, 0.7f, -0.45f), new Vector3(0.15f, 1.4f, 0.15f), m.table);
            Part(table, "LegFR", new Vector3(1.05f, 0.7f, -0.45f), new Vector3(0.15f, 1.4f, 0.15f), m.table);
        }

        static void AddShelf(Transform room, Mats m, Vector3 pos)
        {
            var shelf = Furniture(room, "Shelf", "Bookshelf", pos, new Vector2(1.6f, 0.6f), true);
            Part(shelf, "Body", new Vector3(0f, 1.8f, 0f), new Vector3(1.6f, 3.6f, 0.6f), m.shelf);
            for (int i = 0; i < 3; i++)
                Part(shelf, "Board" + i, new Vector3(0f, 0.9f + i * 0.9f, -0.31f), new Vector3(1.45f, 0.06f, 0.02f), m.board, cast: false);
        }

        // ---------- shared room scaffolding ----------

        /// <summary>
        /// A room. door: the goal's doorstep, (x of the door's middle, y of the doorstep's top); the door stands on it,
        /// 1.0 wide and 1.5 tall (GoalDoor). Standing on the doorstep wins the room.
        /// </summary>
        static RoomCtx NewRoom(Mats m, string title, string goal, Vector3 door, int sunStage, string nextScene, string scenario)
        {
            Vector3 windowCenter = door + new Vector3(0f, 0.75f, 0f);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.35f, 0.42f);

            // Camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.15f, 0.13f, 0.17f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;

            // Sun
            var sunGo = new GameObject("Sun");
            var sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.shadows = LightShadows.Soft;
            sunLight.shadowStrength = 0.8f;
            sunLight.intensity = 1.05f;
            sunLight.color = new Color(1f, 0.95f, 0.85f);

            // Floor and the shadow wall (wall face is the plane z = 0)
            var env = new GameObject("Environment").transform;
            Box(env, "Floor", new Vector3(0f, -0.1f, -4.75f), new Vector3(16f, 0.2f, 9.5f), m.floor);
            var wall = Box(env, "Wall", new Vector3(0f, 5f, 0.2f), new Vector3(16f, 10f, 0.4f), m.wall);
            wall.GetComponent<MeshRenderer>().receiveShadows = false; // the wall only shows our own, walkable shadows

            var windowRoot = new GameObject("Shadow Fold").transform;
            windowRoot.SetParent(env, false);
            var glass = Quad(windowRoot, "Fold anchor", windowCenter + new Vector3(0, 0, -0.014f),
                new Vector2(1.0f, 1.5f), m.fxSoftEdge);
            glass.GetComponent<Renderer>().enabled = false;

            var room = new GameObject("Room").transform;

            // Sun crank
            var game = new GameObject("Game");
            var sun = game.AddComponent<SunController>();
            sun.sunLight = sunLight;
            sun.stage = sunStage;

            // Shadow world
            var wallGo = new GameObject("ShadowWall");
            var shadowWall = wallGo.AddComponent<ShadowWall>();
            shadowWall.sun = sun;
            shadowWall.roomRoot = room;
            shadowWall.shadowMaterial = m.shadow;
            shadowWall.softEdgeMaterial = m.fxSoftEdge;
            shadowWall.wallRect = new Rect(-8f, 0f, 16f, 10f);

            var bounds = new GameObject("ShadowBounds");
            AddBox2D(bounds, new Vector2(0f, -0.5f), new Vector2(18f, 1f));   // floor seam
            AddBox2D(bounds, new Vector2(-8.5f, 5f), new Vector2(1f, 12f));   // left edge of the wall
            AddBox2D(bounds, new Vector2(8.5f, 5f), new Vector2(1f, 12f));    // right edge
            AddBox2D(bounds, new Vector2(0f, 10.5f), new Vector2(18f, 1f));   // ceiling (the stage is 10 tall)

            // The shadow you play as
            var playerGo = new GameObject("ShadowPlayer");
            playerGo.transform.position = new Vector3(-7.3f, 0.47f, -0.06f);
            var capsule = playerGo.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(0.5f, 0.9f);
            capsule.direction = CapsuleDirection2D.Vertical;
            var player = playerGo.AddComponent<ShadowPlayer>();
            var visual = new GameObject("Visual").transform;
            visual.SetParent(playerGo.transform, false);
            DressShadowSpirit(visual, m).player = player;
            player.visual = visual;
            var feel = playerGo.AddComponent<ShadowPlayerVisual>();
            feel.player = player;
            feel.visual = visual;
            feel.puffMaterial = m.player;

            var motes = env.gameObject.AddComponent<DustMotes>();
            motes.material = m.fxMote;

            // level music: a playlist that keeps going from room to room
            var cue = game.AddComponent<MusicCue>();
            cue.clips = new[] { Music("Chill 1"), Music("Chill 2") };
            cue.loopSingle = false;

            // Game flow
            var editor = game.AddComponent<RoomEditor>();
            editor.cam = cam;
            editor.roomRoot = room;

            var controller = game.AddComponent<GameController>();
            controller.cam = cam;
            controller.sun = sun;
            controller.editor = editor;
            controller.shadowWall = shadowWall;
            controller.player = player;
            controller.roomRoot = room;
            controller.roomTitle = title;
            controller.goalText = goal;
            controller.nextScene = nextScene;
            controller.windowGlass = glass.GetComponent<Renderer>();
            controller.windowRect = new Rect(door.x - 0.5f, door.y, 1.0f, 1.5f);

            var demo = game.AddComponent<AutoDemo>();
            demo.scenario = scenario;
            demo.game = controller;
            demo.sun = sun;
            demo.editor = editor;
            demo.shadowWall = shadowWall;
            demo.player = player;
            demo.roomRoot = room;

            // Start the camera at the room view so the scene view in the editor looks right too.
            cam.transform.position = controller.roomCamPos;
            cam.transform.rotation = Quaternion.LookRotation(controller.roomCamTarget - controller.roomCamPos);
            cam.fieldOfView = controller.roomFov;

            // Picture-in-picture of the wall as the shadow will see it, without the room's contents in the way.
            var previewGo = new GameObject("WallPreviewCamera");
            var preview = previewGo.AddComponent<Camera>();
            preview.transform.SetPositionAndRotation(controller.wallCamPos, Quaternion.identity);
            preview.fieldOfView = controller.wallFov;
            preview.rect = new Rect(0.70f, 0.04f, 0.28f, 0.28f);
            preview.depth = 1f;
            preview.cullingMask = ~(1 << RoomLayer);
            preview.clearFlags = CameraClearFlags.SolidColor;
            preview.backgroundColor = cam.backgroundColor;
            preview.nearClipPlane = 0.1f;
            controller.previewCamera = preview;
            sun.skyCameras = new[] { cam, preview };
            AddCozy(m, cam, sunLight, sun, env, windowCenter, controller.windowRect);
            GoalWindowArt.Apply(controller);

            return new RoomCtx { m = m, room = room, controller = controller, sun = sun };
        }

        static void Save(string path)
        {
            var roomRoot = GameObject.Find("Room");
            if (roomRoot != null) FurnitureModels.Dress(roomRoot.transform);
            var game = Object.FindAnyObjectByType<GameController>();
            if (path == RoomPaths[0]) BedroomArt.Apply(game);
            else if (game != null) RoomFurnishings.Apply(game, System.IO.Path.GetFileNameWithoutExtension(path));
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
            Debug.Log("[BUILD] Scene saved to " + path);
        }

        [MenuItem("Borrowed Shadow/Build Windows Player")]
        public static void BuildWindows()
        {
            // -out other/Folder/BorrowedShadow.exe builds somewhere else (e.g. while the usual build is running)
            string output = PlayerPath;
            var cli = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < cli.Length - 1; i++) if (cli[i] == "-out") output = cli[i + 1];
            var options = new BuildPlayerOptions
            {
                scenes = AllScenes(),
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[BUILD] Player {report.summary.result}, {report.summary.totalErrors} errors, output {report.summary.outputPath}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        // ---------- helpers ----------

        static Mats LoadMats()
        {
            return new Mats
            {
                wall = TexMat("Wall", "T_WallPlaster", new Color(0.9f, 0.88f, 0.86f), new Vector2(16f, 9f)),
                floor = TexMat("Floor", "T_FloorBoards", Color.white, new Vector2(16f, 9.5f)),
                crate = Mat("Crate", "Standard", new Color(0.80f, 0.58f, 0.32f)),
                table = Mat("Table", "Standard", new Color(0.47f, 0.31f, 0.21f)),
                shelf = Mat("Shelf", "Standard", new Color(0.32f, 0.47f, 0.58f)),
                board = Mat("ShelfBoard", "Standard", new Color(0.86f, 0.82f, 0.72f)),
                bed = Mat("Bed", "Standard", new Color(0.72f, 0.38f, 0.36f)),
                bedHead = Mat("BedHead", "Standard", new Color(0.45f, 0.24f, 0.22f)),
                pillow = Mat("Pillow", "Standard", new Color(0.95f, 0.94f, 0.9f)),
                rope = Mat("Rope", "Standard", new Color(0.82f, 0.74f, 0.55f)),
                handle = Mat("RopeHandle", "Standard", new Color(0.85f, 0.25f, 0.2f)),
                plank = Mat("Plank", "Standard", new Color(0.62f, 0.5f, 0.34f)),
                screen = Mat("Screen", "Standard", new Color(0.78f, 0.7f, 0.5f)),
                wardrobe = Mat("Wardrobe", "Standard", new Color(0.4f, 0.52f, 0.4f)),
                cabinet = Mat("Cabinet", "Standard", new Color(0.55f, 0.42f, 0.55f)),
                curtain = Mat("Curtain", "Standard", new Color(0.22f, 0.3f, 0.55f)),
                shadow = Mat("Shadow", "Unlit/Color", new Color(0.18f, 0.15f, 0.24f)),
                player = Mat("ShadowPlayer", "Unlit/Color", new Color(0.02f, 0.02f, 0.03f)),
                eye = Mat("ShadowEye", "Unlit/Color", new Color(0.95f, 0.93f, 0.85f)),
                glass = Mat("WindowGlass", "Unlit/Color", new Color(1f, 0.9f, 0.55f)),
                frame = Mat("WindowFrame", "Unlit/Color", new Color(0.36f, 0.28f, 0.22f)),
                mote = Mat("DustMote", "Unlit/Color", new Color(1f, 0.94f, 0.78f)),
                fxSoftEdge = FxMat("FX_ShadowSoftEdge", "Sprites/Default", null, "_Color", Color.white),
                fxHalo = FxMat("FX_Halo", "Legacy Shaders/Particles/Additive", "Assets/Art/FX/T_SoftDot.png", "_TintColor", new Color(1f, 0.8f, 0.5f, 0.32f)),
                fxMote = FxMat("FX_Mote", "Legacy Shaders/Particles/Additive", "Assets/Art/FX/T_SoftDot.png", "_TintColor", new Color(1f, 0.9f, 0.7f, 0.3f)),
                fxBulb = FxMat("FX_Bulb", "Unlit/Color", null, "_Color", new Color(1f, 0.88f, 0.6f)),
                fxWire = FxMat("FX_Wire", "Unlit/Color", null, "_Color", new Color(0.26f, 0.19f, 0.16f)),
                fxStar = FxMat("FX_PaperStar", "Sprites/Default", "Assets/Art/FX/T_Star.png", "_Color", Color.white),
            };
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        /// <summary>Standard material with a painted texture from Assets/Art/Textures (tiled per metre).</summary>
        static Material TexMat(string name, string texture, Color tint, Vector2 tiling)
        {
            var mat = Mat(name, "BorrowedShadow/SoftLit", tint);
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/{texture}.png");
            mat.mainTextureScale = tiling;
            mat.SetFloat("_Glossiness", 0.08f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static System.Collections.Generic.Dictionary<string, Material> ModelMaterials()
        {
            var one = Vector2.one;
            return new System.Collections.Generic.Dictionary<string, Material>
            {
                [FurnitureModels.WoodLight] = TexMat("M_WoodLight", "T_WoodLight", Color.white, one),
                [FurnitureModels.WoodDark] = TexMat("M_WoodDark", "T_WoodDark", Color.white, one),
                [FurnitureModels.PaintBlue] = TexMat("M_PaintBlue", "T_PaintBlue", Color.white, one),
                [FurnitureModels.PaintGreen] = TexMat("M_PaintGreen", "T_PaintGreen", Color.white, one),
                [FurnitureModels.PaintPlum] = TexMat("M_PaintPlum", "T_PaintPlum", Color.white, one),
                [FurnitureModels.PaintRed] = TexMat("M_PaintRed", "T_PaintRed", Color.white, one),
                [FurnitureModels.FabricCream] = TexMat("M_FabricCream", "T_FabricCream", Color.white, one),
                [FurnitureModels.FabricRose] = TexMat("M_FabricRose", "T_FabricRose", Color.white, one),
                [FurnitureModels.CurtainCloth] = TexMat("M_Curtain", "T_Curtain", Color.white, one),
                [FurnitureModels.BookA] = TexMat("M_BookRed", "T_BookCloth", new Color(0.8f, 0.4f, 0.34f), one),
                [FurnitureModels.BookB] = TexMat("M_BookOchre", "T_BookCloth", new Color(0.88f, 0.72f, 0.42f), one),
                [FurnitureModels.BookC] = TexMat("M_BookTeal", "T_BookCloth", new Color(0.38f, 0.62f, 0.64f), one),
                [FurnitureModels.Rope] = TexMat("M_Rope", "T_Rope", Color.white, one),
                [FurnitureModels.Brass] = TexMat("M_Brass", "T_Brass", Color.white, one),
                [FurnitureModels.ScreenPaper] = TexMat("M_ScreenPaper", "T_ScreenPanel", new Color(0.82f, 0.8f, 0.78f), one),
                [FurnitureModels.Rug] = TexMat("M_Rug", "T_Rug", Color.white, one),
            };
        }

        /// <summary>Effect materials (additive glow, sprites): their colour property is not always _Color.</summary>
        static Material FxMat(string name, string shader, string texturePath, string colorProperty, Color color)
        {
            EnsureFolder("Assets", "Materials");
            string path = "Assets/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader == null || mat.shader.name != shader)
            {
                mat.shader = Shader.Find(shader);
            }
            if (texturePath != null) mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (mat.HasProperty(colorProperty)) mat.SetColor(colorProperty, color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// The cosy pass shared by every scene: soft glow + warm grade on the camera, a sky-tinted fill light,
        /// a faint haze, a glow around the goal window, fairy lights and paper stars along the top of the wall,
        /// a wooden moulding, and a rug. None of it casts a wall shadow or touches gameplay.
        /// </summary>
        static void AddCozy(Mats m, Camera cam, Light sunLight, SunController sun, Transform env, Vector3 windowCenter, Rect windowRect)
        {
            var glow = cam.gameObject.AddComponent<SoftGlow>();
            glow.shader = Shader.Find("Hidden/BorrowedShadow/SoftGlow");

            sunLight.shadowStrength = 0.6f;
            var fillGo = new GameObject("FillLight");
            fillGo.transform.rotation = Quaternion.Euler(55f, -10f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.shadows = LightShadows.None;
            fill.intensity = 0.3f;
            sun.fillLight = fill;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 14f;
            RenderSettings.fogEndDistance = 55f;

            if (env.Find("Shadow Fold") == null) // The menu backdrop still has an ordinary window.
            {
                var halo = Quad(env, "WindowGlow", windowCenter + new Vector3(0f, 0f, -0.004f), new Vector2(3.6f, 3.6f), m.fxHalo);
                halo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var lightsGo = new GameObject("StringLights");
            lightsGo.transform.SetParent(env, false);
            var lights = lightsGo.AddComponent<StringLights>();
            lights.wireMaterial = m.fxWire;
            lights.bulbMaterial = m.fxBulb;
            lights.haloMaterial = m.fxHalo;
            lights.starMaterial = m.fxStar;
            lights.avoid = windowRect;

            FurnitureModels.Decor(env, "CrownMoulding", new Vector3(0f, 9.93f, -0.06f), new Vector3(16.1f, 0.14f, 0.12f), 0.03f, FurnitureModels.WoodDark);
            FurnitureModels.Decor(env, "Rug", new Vector3(0f, 0.012f, -4.6f), new Vector3(7f, 0.024f, 3.6f), 0.011f, FurnitureModels.Rug, true);
        }

        static Material Mat(string name, string shader, Color color)
        {
            string path = "Assets/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader == null || mat.shader.name != shader)
            {
                mat.shader = Shader.Find(shader);
            }
            mat.color = color;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.12f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Quad(Transform parent, string name, Vector3 pos, Vector2 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        static Transform Furniture(Transform room, string name, string display, Vector3 pos, Vector2 footprint, bool movable)
        {
            var go = new GameObject(name) { layer = RoomLayer };
            go.transform.SetParent(room, false);
            go.transform.position = pos;
            var f = go.AddComponent<global::BorrowedShadow.Furniture>();
            f.displayName = display;
            f.footprint = footprint;
            f.movable = movable;
            return go.transform;
        }

        /// <summary>
        /// A box part. cast: throws a wall shadow at all. solid: that shadow can be stood on.
        /// Non-solid parts (ropes, cords) also lose their 3D collider so they never block mouse clicks.
        /// </summary>
        static GameObject Part(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat,
            bool cast = true, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = RoomLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!solid || parent.GetComponentInParent<global::BorrowedShadow.Furniture>() == null)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            if (cast)
            {
                var caster = go.AddComponent<ShadowCaster>();
                caster.solid = solid;
            }
            return go;
        }

        static void AddBox2D(GameObject go, Vector2 offset, Vector2 size)
        {
            var b = go.AddComponent<BoxCollider2D>();
            b.offset = offset;
            b.size = size;
        }
    }
}
