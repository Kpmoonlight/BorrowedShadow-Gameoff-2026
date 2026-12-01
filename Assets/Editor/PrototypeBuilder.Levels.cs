using UnityEngine;

namespace BorrowedShadow.EditorTools
{
    /// <summary>
    /// Rooms 6..15. Each one combines ideas from rooms 1..5, a little harder each time:
    /// the right hour, rebuilding the stairs, letting a shadow fall on you, ropes in a chain,
    /// curtains and blinds that hold back half the day. Every solution is played by AutoDemo.
    /// Geometry notes: a box's shadow top is its height minus (sun drop x distance from the wall);
    /// dawn/dusk drop 0.22, morning/afternoon 0.40, noon 0.60 per metre. The shadow jumps 2.3 high.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>
        /// Adds rooms 6..15 and the 15-room menu without regenerating rooms 1..5 (their scenes may carry hand edits),
        /// points Room 5 at Room 6, then builds the player.
        /// Batch: -executeMethod BorrowedShadow.EditorTools.PrototypeBuilder.AddNewRoomsAndBuild
        /// </summary>
        [UnityEditor.MenuItem("Borrowed Shadow/Add Rooms 6-15 (keep 1-5)")]
        public static void AddNewRooms()
        {
            var m = LoadMats();
            FurnitureModels.Begin(ModelMaterials());
            BuildRooms6To15(m);
            BuildMenu(m);

            var room5 = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(RoomPaths[4]);
            var game5 = Object.FindAnyObjectByType<GameController>();
            game5.nextScene = "Room06";
            UnityEditor.EditorUtility.SetDirty(game5);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(room5);

            var paths = AllScenes();
            var scenes = new UnityEditor.EditorBuildSettingsScene[paths.Length];
            for (int i = 0; i < paths.Length; i++) scenes[i] = new UnityEditor.EditorBuildSettingsScene(paths[i], true);
            UnityEditor.EditorBuildSettings.scenes = scenes;
            UnityEditor.AssetDatabase.SaveAssets();
            ExportLayout();
        }

        public static void AddNewRoomsAndBuild()
        {
            AddNewRooms();
            BuildWindows();
        }

        /// <summary>
        /// Rebuild only the rooms named on the command line (-rooms 6,8,10), art passes included, then build the player.
        /// Batch: -executeMethod BorrowedShadow.EditorTools.PrototypeBuilder.RebuildRoomsAndBuild -rooms 8,10
        /// </summary>
        public static void RebuildRoomsAndBuild()
        {
            string list = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-rooms") list = args[i + 1];
            if (string.IsNullOrEmpty(list)) { Debug.LogError("[BUILD] -rooms missing"); return; }
            var m = LoadMats();
            FurnitureModels.Begin(ModelMaterials());
            foreach (var part in list.Split(','))
            {
                if (!int.TryParse(part.Trim(), out int n)) continue;
                switch (n)
                {
                    case 1: BuildRoom01(m); break;
                    case 2: BuildRoom02(m); break;
                    case 3: BuildRoom03(m); break;
                    case 4: BuildRoom04(m); break;
                    case 5: BuildRoom05(m); break;
                    case 6: BuildRoom06(m); break;
                    case 7: BuildRoom07(m); break;
                    case 8: BuildRoom08(m); break;
                    case 9: BuildRoom09(m); break;
                    case 10: BuildRoom10(m); break;
                    case 11: BuildRoom11(m); break;
                    case 12: BuildRoom12(m); break;
                    case 13: BuildRoom13(m); break;
                    case 14: BuildRoom14(m); break;
                    case 15: BuildRoom15(m); break;
                    case 16: BuildRoom16(m); break;
                    case 17: BuildRoom17(m); break;
                    case 18: BuildRoom18(m); break;
                    case 19: BuildRoom19(m); break;
                    case 20: BuildRoom20(m); break;
                    case 0: BuildMenu(m); break;
                    default: Debug.LogWarning("[BUILD] room " + n + " is not rebuilt by this method"); break;
                }
                Debug.Log("[BUILD] rebuilt room " + n);
            }
            UnityEditor.AssetDatabase.SaveAssets();
            BuildWindows();
        }

        static void BuildRooms6To15(Mats m)
        {
            BuildRoom06(m); BuildRoom07(m); BuildRoom08(m); BuildRoom09(m); BuildRoom10(m);
            BuildRoom11(m); BuildRoom12(m); BuildRoom13(m); BuildRoom14(m);
            BuildRooms15To20(m);
        }

        // ---------- furniture kit ----------

        static Transform AddCrate(Transform room, Mats m, Vector3 pos, string name = "Crate")
        {
            var crate = Furniture(room, name, "Crate", pos, new Vector2(1f, 1f), true);
            Part(crate, "Box", new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f), m.crate);
            return crate;
        }

        static Transform AddTable(Transform room, Mats m, Vector3 pos, bool movable)
        {
            AddTable(room, m, pos);
            var t = room.Find("Table");
            t.GetComponent<global::BorrowedShadow.Furniture>().movable = movable;
            return t;
        }

        static Transform AddShelf(Transform room, Mats m, Vector3 pos, bool movable)
        {
            AddShelf(room, m, pos);
            var s = room.Find("Shelf");
            s.GetComponent<global::BorrowedShadow.Furniture>().movable = movable;
            return s;
        }

        static Transform AddWardrobe(Transform room, Mats m, Vector3 pos, string name = "Wardrobe")
        {
            var w = Furniture(room, name, "Wardrobe", pos, new Vector2(1.6f, 0.8f), false);
            Part(w, "Body", new Vector3(0f, 2.1f, 0f), new Vector3(1.6f, 4.2f, 0.8f), m.wardrobe);
            return w;
        }

        static Transform AddCabinet(Transform room, Mats m, Vector3 pos)
        {
            var c = Furniture(room, "Cabinet", "Tall Cabinet", pos, new Vector2(1.2f, 0.5f), false);
            Part(c, "Body", new Vector3(0f, 1.75f, 0f), new Vector3(1.2f, 3.5f, 0.5f), m.cabinet);
            return c;
        }

        static Transform AddScreen(Transform room, Mats m, Vector3 pos)
        {
            var screen = Furniture(room, "Screen", "Folding Screen", pos, new Vector2(1.6f, 0.4f), false);
            Part(screen, "Body", new Vector3(0f, 2.05f, 0f), new Vector3(1.6f, 4.1f, 0.4f), m.screen);
            for (int i = 0; i < 3; i++)
                Part(screen, "Seam" + i, new Vector3(-0.4f + i * 0.4f, 2.05f, -0.21f), new Vector3(0.03f, 4.0f, 0.02f), m.frame, cast: false);
            return screen;
        }

        static Transform AddBed(Transform room, Mats m, Vector3 pos)
        {
            var bed = Furniture(room, "Bed", "Bed", pos, new Vector2(4f, 2.2f), false);
            Part(bed, "Frame", new Vector3(0f, 0.3f, 0f), new Vector3(4f, 0.6f, 2.2f), m.bed);
            Part(bed, "Headboard", new Vector3(1.9f, 0.55f, 0f), new Vector3(0.2f, 1.1f, 2.2f), m.bedHead);
            Part(bed, "Pillow", new Vector3(1.35f, 0.68f, 0f), new Vector3(0.6f, 0.16f, 1.4f), m.pillow, cast: false);
            return bed;
        }

        /// <summary>A board on two cords (pivot at the board's underside). It lands at "to" when its rope is pulled.</summary>
        static Transform AddPlank(Transform room, Mats m, string name, Vector3 start)
        {
            var plank = new GameObject(name) { layer = RoomLayer }.transform;
            plank.SetParent(room, false);
            plank.position = start;
            Part(plank, "Board", new Vector3(0f, 0.075f, 0f), new Vector3(2.2f, 0.15f, 0.8f), m.plank);
            Part(plank, "CordL", new Vector3(-0.95f, 3.15f, 0f), new Vector3(0.04f, 6f, 0.04f), m.rope, solid: false);
            Part(plank, "CordR", new Vector3(0.95f, 3.15f, 0f), new Vector3(0.04f, 6f, 0.04f), m.rope, solid: false);
            return plank;
        }

        static Mechanism AddRope(Transform room, Mats m, string name, Vector3 pos, float handleY)
        {
            var mech = AddRope(room, m, pos, handleY);
            mech.gameObject.name = name;
            return mech;
        }

        static void Lower(Mechanism mech, Transform target, Vector3 to, float delay = 0.3f)
        {
            var list = new System.Collections.Generic.List<Mechanism.Motion>(mech.motions);
            list.Add(new Mechanism.Motion { target = target, toLocalPosition = to, delay = delay, duration = 1.4f });
            mech.motions = list.ToArray();
        }

        /// <summary>
        /// A curtain on the left (it keeps dawn and morning out) or blinds on the right (afternoon and dusk).
        /// The rope draws it aside and lets that half of the day in.
        /// </summary>
        static void AddDrape(RoomCtx ctx, Mats m, Mechanism mech, bool left)
        {
            float x = left ? -7.9f : 7.9f;
            string name = left ? "Curtain" : "Blinds";
            Decor(ctx.room, name + "Rod", new Vector3(x, 9.75f, -4.75f), new Vector3(0.08f, 0.08f, 8.6f), m.frame);
            var drape = Decor(ctx.room, name, new Vector3(x, 5.0f, -4.75f), new Vector3(0.1f, 9.4f, 8.0f), m.curtain);
            var list = new System.Collections.Generic.List<Mechanism.Motion>(mech.motions)
            {
                new Mechanism.Motion
                {
                    target = drape.transform,
                    toLocalPosition = new Vector3(x, 5.0f, -8.6f),
                    animateScale = true,
                    toLocalScale = new Vector3(0.25f, 9.4f, 1.4f),
                    delay = 0.3f,
                    duration = 1.4f,
                },
            };
            mech.motions = list.ToArray();
            mech.sun = ctx.sun;
            if (left) mech.unlockMinStage = 0; else mech.unlockMaxStage = 4;
        }

        // Rooms 02-15 as redesigned on 2026-11-30 (ArtSource/Levels/level_plan.md, drawn up with ChatGPT):
        // furniture is dragged by its cloth handle, ropes are pulled with the mouse, rope shadows are ladders,
        // and a shadow landing on the kid never lifts it. Positions below are the starting layout; the plan
        // (and AutoDemo) give the layout that solves each room.

        static void Movable(Transform piece) => piece.GetComponent<global::BorrowedShadow.Furniture>().movable = true;

        static void Allow(RoomCtx ctx, int min, int max, string reason)
        {
            ctx.sun.minStage = min;
            ctx.sun.maxStage = max;
            ctx.sun.lockedReason = reason;
        }

    }
}
