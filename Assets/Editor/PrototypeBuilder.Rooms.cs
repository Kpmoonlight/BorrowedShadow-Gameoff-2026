using UnityEngine;

namespace BorrowedShadow.EditorTools
{
    /// <summary>
    /// The rooms of ArtSource/Levels/level_plan_v3.md (2026-12-02): chapter 1 the basics (2-4), chapter 2 near and far
    /// (5-9: furniture pushed back from the wall has a lower shadow, and slides further when the hour changes),
    /// chapter 3 relay (10-14: the kid waits up high while the same furniture is carried over to build the next stretch).
    /// Every number here was checked with Tools/rooms_v3.py (the solver) before it was played by AutoDemo.
    /// The stage is 16 x 10; door = (x of the door's middle, top of its doorstep); planks wait hidden above y 10.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const float Hidden = 11.3f;   // where a plank waits until its rope is pulled (its shadow is above the stage)

        static Transform AddShelfNamed(Transform room, Mats m, string name, Vector3 pos, bool movable)
        {
            var shelf = Furniture(room, name, "Bookshelf", pos, new Vector2(1.6f, 0.6f), movable);
            Part(shelf, "Body", new Vector3(0f, 1.8f, 0f), new Vector3(1.6f, 3.6f, 0.6f), m.shelf);
            for (int i = 0; i < 3; i++)
                Part(shelf, "Board" + i, new Vector3(0f, 0.9f + i * 0.9f, -0.31f), new Vector3(1.45f, 0.06f, 0.02f), m.board, cast: false);
            return shelf;
        }

        static Transform AddBedNamed(Transform room, Mats m, string name, Vector3 pos)
        {
            var bed = Furniture(room, name, "Bed", pos, new Vector2(4f, 2.2f), false);
            Part(bed, "Frame", new Vector3(0f, 0.3f, 0f), new Vector3(4f, 0.6f, 2.2f), m.bed);
            Part(bed, "Headboard", new Vector3(1.9f, 0.55f, 0f), new Vector3(0.2f, 1.1f, 2.2f), m.bedHead);
            Part(bed, "Pillow", new Vector3(1.35f, 0.68f, 0f), new Vector3(0.6f, 0.16f, 1.4f), m.pillow, cast: false);
            return bed;
        }

        static Transform AddCabinetNamed(Transform room, Mats m, string name, Vector3 pos)
        {
            var c = Furniture(room, name, "Tall Cabinet", pos, new Vector2(1.2f, 0.5f), false);
            Part(c, "Body", new Vector3(0f, 1.75f, 0f), new Vector3(1.2f, 3.5f, 0.5f), m.cabinet);
            return c;
        }

        const float CordLength = 1.6f;

        /// <summary>
        /// A short pull cord (2026-12-02): it hangs from a little hook on the back wall at (x, z close to the wall),
        /// casts no shadow and is no ladder; it is only for the mouse. Used where a rope's job is to be found and pulled
        /// (hidden behind furniture that starts against the wall in front of it), not to be climbed.
        /// </summary>
        static Mechanism AddPullCord(Transform room, Mats m, string name, Vector3 pos, float handleY)
        {
            var go = new GameObject(name) { layer = RoomLayer };
            go.transform.SetParent(room, false);
            go.transform.position = pos;
            var ropeRoot = new GameObject("Rope") { layer = RoomLayer }.transform;
            ropeRoot.SetParent(go.transform, false);
            ropeRoot.localPosition = new Vector3(0f, handleY, 0f);
            Part(ropeRoot, "Handle", new Vector3(0f, 0.2f, 0f), new Vector3(0.22f, 0.4f, 0.22f), m.handle, cast: false, solid: false);
            Part(ropeRoot, "Cord", new Vector3(0f, 0.4f + CordLength / 2f, 0f), new Vector3(0.04f, CordLength, 0.04f), m.rope, cast: false, solid: false);
            float hookY = pos.y + handleY + 0.4f + CordLength + 0.04f;
            Decor(room, name + " hook", new Vector3(pos.x, hookY, pos.z / 2f), new Vector3(0.05f, 0.05f, -pos.z), m.frame);
            var mech = go.AddComponent<Mechanism>();
            var rope = go.AddComponent<PullRope>();
            rope.ropeRoot = ropeRoot;
            rope.mechanism = mech;
            return mech;
        }

        /// <summary>A plank that waits above the stage and comes down to `to` when the rope is pulled.</summary>
        static void PlankOn(Transform room, Mats m, Mechanism rope, string name, Vector3 to, float delay = 0.3f)
        {
            var plank = AddPlank(room, m, name, new Vector3(to.x, Hidden, to.z));
            Lower(rope, plank, to, delay);
        }

        // ---------------------------------------------------------------- chapter 1

        static void BuildRoom02(Mats m)
        {
            var ctx = NewRoom(m, "Room 2 · The Rope", "Goal: pull the rope down, then set the table under its shadow and climb",
                new Vector3(5.0f, 5.0f, 0f), 2, "Room03", "room02");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Only noon reaches this room");
            AddTable(room, m, new Vector3(4.5f, 0f, -5.5f));
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(-1.5f, 0f, -2.0f), 6.1f), "Plank", new Vector3(2.1f, 5.57f, -1.6f));
            Save(RoomPaths[1]);
        }

        static void BuildRoom03(Mats m)
        {
            var ctx = NewRoom(m, "Room 3 · Wait for the Sun", "Goal: stand on the plank and let the sun carry the rope across",
                new Vector3(5.7f, 6.4f, 0f), 2, "Room04", "room03");
            var room = ctx.room;
            Allow(ctx, 0, 2, "The afternoon sun does not reach this room");
            AddTable(room, m, new Vector3(5.25f, 0f, -6.0f));
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(-2.0f, 0f, -7.0f), 8.8f), "Plank", new Vector3(0f, 5.0f, -0.6f));
            Save(RoomPaths[2]);
        }

        static void BuildRoom04(Mats m)
        {
            var ctx = NewRoom(m, "Room 4 · The Curtain", "Goal: one pull opens the curtain and lowers a plank",
                new Vector3(5.8f, 6.1f, 0f), 2, "Room05", "room04");
            var room = ctx.room;
            Allow(ctx, 2, 4, "The curtain keeps dawn and morning out");
            AddTable(room, m, new Vector3(4.0f, 0f, -6.0f));
            AddShelf(room, m, new Vector3(6.5f, 0f, -6.75f));
            var mech = AddRope(room, m, "PullRope", new Vector3(-4.0f, 0f, -4.0f), 7.6f);
            AddDrape(ctx, m, mech, left: true);
            PlankOn(room, m, mech, "Plank", new Vector3(2.1f, 6.15f, -1.25f));
            Save(RoomPaths[3]);
        }

        // ---------------------------------------------------------------- chapter 2: near and far

        static void BuildRoom05(Mats m)
        {
            var ctx = NewRoom(m, "Room 5 · Push It Back", "Goal: by the wall the wardrobe is too tall to climb. Pull it out a little",
                new Vector3(6.3f, 6.2f, 0f), 2, "Room06", "room05");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Only noon reaches this room");
            AddTable(room, m, new Vector3(-4.5f, 0f, -6.5f));
            Movable(AddWardrobe(room, m, new Vector3(4.5f, 0f, -6.0f)));
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(0.5f, 0f, -1.0f), 7.57f), "Plank", new Vector3(3.5f, 6.41f, -1.0f));
            Save(RoomPaths[4]);
        }

        static void BuildRoom06(Mats m)
        {
            var ctx = NewRoom(m, "Room 6 · One Behind the Other", "Goal: two bookshelves, the same height. Stairs need one further back",
                new Vector3(6.4f, 6.0f, 0f), 2, "Room07", "room06");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Only noon reaches this room");
            AddShelfNamed(room, m, "Shelf", new Vector3(-3.0f, 0f, -7.6f), true);
            AddShelfNamed(room, m, "Shelf B", new Vector3(3.5f, 0f, -7.6f), true);
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(0.4f, 0f, -1.0f), 7.5f), "Plank", new Vector3(3.3f, 6.21f, -1.0f));
            Save(RoomPaths[5]);
        }

        static void BuildRoom07(Mats m)
        {
            var ctx = NewRoom(m, "Room 7 · The Screen", "Goal: the screen's shadow walks with the sun. Find the hour it becomes a step",
                new Vector3(-5.6f, 6.3f, 0f), 2, "Room08", "room07");
            var room = ctx.room;
            Allow(ctx, 0, 4, "");
            AddScreen(room, m, new Vector3(3.6f, 0f, -4.6f));
            AddTable(room, m, new Vector3(5.6f, 0f, -7.0f));
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(1.3f, 0f, -0.6f), 6.6f), "Plank", new Vector3(-2.4f, 6.3f, -1.0f));
            Save(RoomPaths[6]);
        }

        static void BuildRoom08(Mats m)
        {
            var ctx = NewRoom(m, "Room 8 · Behind the Beds", "Goal: the beds keep you from the wall. Let the morning light carry the shadows over",
                new Vector3(2.9f, 6.4f, 0f), 2, "Room09", "room08");
            var room = ctx.room;
            Allow(ctx, 0, 2, "Afternoon and dusk do not reach this room");
            AddBedNamed(room, m, "Bed", new Vector3(-2.0f, 0f, -1.3f));
            AddBedNamed(room, m, "Bed B", new Vector3(2.0f, 0f, -1.3f));
            AddTable(room, m, new Vector3(-5.0f, 0f, -7.0f));
            AddShelf(room, m, new Vector3(-5.5f, 0f, -5.0f), true);
            Movable(AddWardrobe(room, m, new Vector3(5.5f, 0f, -7.0f)));
            AddRope(room, m, "PullRope", new Vector3(-0.56f, 0f, -0.8f), 7.39f);
            Save(RoomPaths[7]);
        }

        static void BuildRoom09(Mats m)
        {
            var ctx = NewRoom(m, "Room 9 · The Right Hour", "Goal: the right hour, and the wardrobe just far enough from the wall",
                new Vector3(6.4f, 6.6f, 0f), 2, "Room10", "room09");
            var room = ctx.room;
            Allow(ctx, 2, 4, "The curtain keeps dawn and morning out");
            AddCrate(room, m, new Vector3(3.5f, 0f, -7.0f));
            AddCabinet(room, m, new Vector3(-5.65f, 0f, -5.0f));
            AddBedNamed(room, m, "Bed", new Vector3(1.6f, 0f, -1.3f));
            Movable(AddWardrobe(room, m, new Vector3(5.6f, 0f, -7.3f)));
            AddDrape(ctx, m, AddRope(room, m, "PullRope", new Vector3(0.7f, 0f, -3.5f), 8.0f), left: true);
            Save(RoomPaths[8]);
        }

        // ---------------------------------------------------------------- chapter 3: relay

        static void BuildRoom10(Mats m)
        {
            var ctx = NewRoom(m, "Room 10 · Build It Twice", "Goal: over the wardrobe, then bring the steps along for the other side",
                new Vector3(6.3f, 5.3f, 0f), 2, "Room11", "room10");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Only noon reaches this room");
            AddWardrobe(room, m, new Vector3(0f, 0f, -0.6f), "Wardrobe Divider");
            AddTable(room, m, new Vector3(-5.0f, 0f, -6.5f));
            AddShelf(room, m, new Vector3(-2.5f, 0f, -7.4f), true);
            Save(RoomPaths[9]);
        }

        static void BuildRoom11(Mats m)
        {
            var ctx = NewRoom(m, "Room 11 · The Hidden Rope", "Goal: a rope hides behind the bookshelf. The far side needs its plank",
                new Vector3(7.0f, 6.6f, 0f), 2, "Room12", "room11");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Only noon reaches this room");
            AddWardrobe(room, m, new Vector3(-0.5f, 0f, -0.6f), "Wardrobe Divider");
            AddTable(room, m, new Vector3(-5.0f, 0f, -6.6f));
            AddShelf(room, m, new Vector3(6.25f, 0f, -0.5f), true);
            PlankOn(room, m, AddPullCord(room, m, "PullCord X", new Vector3(6.25f, 0f, -0.4f), 1.2f), "Plank", new Vector3(4.9f, 5.61f, -1.0f));
            Save(RoomPaths[10]);
        }

        static void BuildRoom12(Mats m)
        {
            var ctx = NewRoom(m, "Room 12 · Two Walls", "Goal: two cabinets, three stretches of wall. Carry the steps over twice",
                new Vector3(7.1f, 5.5f, 0f), 2, "Room13", "room12");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Only noon reaches this room");
            AddCabinetNamed(room, m, "Cabinet", new Vector3(-3.2f, 0f, -0.5f));
            AddCabinetNamed(room, m, "Cabinet B", new Vector3(3.2f, 0f, -0.5f));
            AddTable(room, m, new Vector3(-5.0f, 0f, -6.6f));
            AddShelf(room, m, new Vector3(-1.0f, 0f, -7.4f), true);
            Save(RoomPaths[11]);
        }

        static void BuildRoom13(Mats m)
        {
            var ctx = NewRoom(m, "Room 13 · Don't Pull Yet", "Goal: one rope's plank would block the climb. Pull it from up high",
                new Vector3(4.8f, 6.1f, 0f), 2, "Room14", "room13");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Only noon reaches this room");
            AddTable(room, m, new Vector3(5.0f, 0f, -6.6f));
            AddShelf(room, m, new Vector3(2.0f, 0f, -7.4f), true);
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(-1.0f, 0f, -0.8f), 6.5f), "Plank", new Vector3(-3.4f, 6.75f, -0.9f));
            PlankOn(room, m, AddRope(room, m, "PullRope B", new Vector3(-7.4f, 0f, -0.4f), 8.6f), "Plank B", new Vector3(-0.3f, 6.36f, -0.9f));
            Save(RoomPaths[12]);
        }

        static void BuildRoom14(Mats m)
        {
            var ctx = NewRoom(m, "Room 14 · Far and Slanted", "Goal: one wardrobe, two jobs. Behind the beds, wait for the morning",
                new Vector3(4.8f, 5.45f, 0f), 2, "Room15", "room14");
            var room = ctx.room;
            Allow(ctx, 0, 2, "Afternoon and dusk do not reach this room");
            AddWardrobe(room, m, new Vector3(-1.0f, 0f, -0.6f), "Wardrobe Divider");
            AddBedNamed(room, m, "Bed", new Vector3(1.8f, 0f, -1.3f));
            AddBedNamed(room, m, "Bed B", new Vector3(5.8f, 0f, -1.3f));
            AddTable(room, m, new Vector3(-5.0f, 0f, -6.6f));
            Movable(AddWardrobe(room, m, new Vector3(-3.0f, 0f, -7.2f)));
            Save(RoomPaths[13]);
        }

        // ---------------------------------------------------------------- chapter 4: everything

        static Transform AddScreenNamed(Transform room, Mats m, string name, Vector3 pos)
        {
            var screen = Furniture(room, name, "Folding Screen", pos, new Vector2(1.6f, 0.4f), false);
            Part(screen, "Body", new Vector3(0f, 2.05f, 0f), new Vector3(1.6f, 4.1f, 0.4f), m.screen);
            for (int i = 0; i < 3; i++)
                Part(screen, "Seam" + i, new Vector3(-0.4f + i * 0.4f, 2.05f, -0.21f), new Vector3(0.03f, 4.0f, 0.02f), m.frame, cast: false);
            return screen;
        }

        static void BuildRoom15(Mats m)
        {
            // room 11 with three ropes: the hidden one lowers the bridge, one lowers the plank up to the doorstep,
            // and one (on the right, by itself) only drops a plank onto the bridge and ruins it
            var ctx = NewRoom(m, "Room 15 · Three Ropes", "Goal: three ropes. One hides, one helps, one does harm",
                new Vector3(-0.6f, 7.2f, 0f), 2, "Room16", "room15");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Only noon reaches this room");
            AddWardrobe(room, m, new Vector3(-0.5f, 0f, -0.6f), "Wardrobe Divider");
            AddTable(room, m, new Vector3(-5.0f, 0f, -6.6f));
            AddShelf(room, m, new Vector3(6.25f, 0f, -0.5f), true);
            PlankOn(room, m, AddPullCord(room, m, "PullCord X", new Vector3(6.25f, 0f, -0.4f), 1.2f), "Plank", new Vector3(5.6f, 5.61f, -1.0f));
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(-7.4f, 0f, -0.4f), 8.6f), "Plank B", new Vector3(2.2f, 6.86f, -1.0f));   // out of a jump's reach from the wardrobe's top
            PlankOn(room, m, AddRope(room, m, "PullRope D", new Vector3(7.4f, 0f, -0.4f), 8.6f), "Plank C", new Vector3(5.6f, 6.25f, -1.0f));
            Save(RoomPaths[14]);
        }

        static void BuildRoom16(Mats m)
        {
            // behind the curtain: the screen's dawn shadow is the step over the wardrobe; the table has to follow
            var ctx = NewRoom(m, "Room 16 · Behind the Curtain", "Goal: the step you need comes at dawn. Then bring the table over",
                new Vector3(6.9f, 3.4f, 0f), 2, "Room17", "room16");
            var room = ctx.room;
            Allow(ctx, 2, 4, "The curtain keeps dawn and morning out");
            AddWardrobe(room, m, new Vector3(0.5f, 0f, -0.6f), "Wardrobe Divider");
            AddScreen(room, m, new Vector3(-4.2f, 0f, -4.6f));
            AddTable(room, m, new Vector3(5.0f, 0f, -6.8f));
            AddDrape(ctx, m, AddRope(room, m, "PullRope", new Vector3(-7.4f, 0f, -0.4f), 8.6f), left: true);
            Save(RoomPaths[15]);
        }

        static void BuildRoom17(Mats m)
        {
            // the screen walks: at dawn and dusk its shadow walls the start off (cross at noon); up at dawn, down at dusk
            var ctx = NewRoom(m, "Room 17 · The Screen Walks", "Goal: cross at noon, climb at dawn, come down at dusk",
                new Vector3(-7.25f, 7.0f, 0f), 2, "Room18", "room17");
            var room = ctx.room;
            Allow(ctx, 0, 2, "The blinds keep afternoon and dusk out");
            AddScreen(room, m, new Vector3(-2.6f, 0f, -4.6f));
            AddTable(room, m, new Vector3(2.4f, 0f, -0.7f), false);
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(2.5f, 0f, -0.6f), 6.6f), "Plank", new Vector3(0.5f, 6.56f, -0.9f));   // rope clear of the plank's slanted shadow
            AddDrape(ctx, m, AddRope(room, m, "PullRope B", new Vector3(-5.6f, 0f, -0.6f), 6.75f), left: false);   // its shadow clear of the doorstep above
            Save(RoomPaths[16]);
        }

        static void BuildRoom18(Mats m)
        {
            // both sides: one screen is the step at dusk on the left, and at dawn it has walked over to the right
            var ctx = NewRoom(m, "Room 18 · Both Sides", "Goal: the same screen, on both sides of the wardrobe",
                new Vector3(7.2f, 5.0f, 0f), 2, "Room19", "room18");
            var room = ctx.room;
            Allow(ctx, 2, 2, "Curtain and blinds: only noon gets in");
            AddWardrobe(room, m, new Vector3(-1.0f, 0f, -0.6f), "Wardrobe Divider");
            AddScreenNamed(room, m, "Screen", new Vector3(0.48f, 0f, -4.6f));
            AddScreenNamed(room, m, "Screen B", new Vector3(2.4f, 0f, -4.6f));
            AddTable(room, m, new Vector3(-5.0f, 0f, -6.6f));
            AddDrape(ctx, m, AddRope(room, m, "PullRope", new Vector3(-7.4f, 0f, -0.4f), 8.6f), left: true);
            AddDrape(ctx, m, AddRope(room, m, "PullRope B", new Vector3(7.4f, 0f, -0.4f), 8.6f), left: false);
            Save(RoomPaths[17]);
        }

        static void BuildRoom19(Mats m)
        {
            // one wardrobe: pushed back, the step over the wall at noon; carried deep behind the beds, at dawn it slides
            // under the rope that leads to the plank and the doorstep
            var ctx = NewRoom(m, "Room 19 · One Wardrobe", "Goal: one wardrobe, the curtain, a rope. Mind the hour",
                new Vector3(-2.5f, 7.3f, 0f), 2, "Room20", "room19");
            var room = ctx.room;
            Allow(ctx, 2, 2, "The curtain keeps dawn and morning out");
            AddWardrobe(room, m, new Vector3(-1.0f, 0f, -0.6f), "Wardrobe Divider");
            AddBedNamed(room, m, "Bed", new Vector3(1.8f, 0f, -1.3f));
            AddBedNamed(room, m, "Bed B", new Vector3(5.8f, 0f, -1.3f));
            AddTable(room, m, new Vector3(-5.0f, 0f, -6.6f));
            Movable(AddWardrobe(room, m, new Vector3(-3.0f, 0f, -7.2f)));
            AddDrape(ctx, m, AddRope(room, m, "PullRope", new Vector3(-7.4f, 0f, -0.4f), 8.6f), left: true);
            PlankOn(room, m, AddRope(room, m, "PullRope B", new Vector3(3.2f, 0f, -0.6f), 7.25f), "Plank", new Vector3(0.8f, 7.11f, -1.0f));   // clear of the drop onto the wardrobe, and of the rope above it
            Save(RoomPaths[18]);
        }

        static void BuildRoom20(Mats m)
        {
            // home: the curtain's rope hides behind the wardrobe; pushed back a little, the wardrobe takes you over the
            // wall at noon; carried deep behind the beds, at dawn it carries on from the screen's shadow (which has
            // walked over to the right) to the rope, the plank and the doorstep
            var ctx = NewRoom(m, "Room 20 · Home", "Goal: the last fold. Everything you have learned",
                new Vector3(3.6f, 7.2f, 0f), 2, "", "room20");
            var room = ctx.room;
            Allow(ctx, 2, 2, "The curtain keeps dawn and morning out");
            AddWardrobe(room, m, new Vector3(-1.0f, 0f, -0.6f), "Wardrobe Divider");
            AddBedNamed(room, m, "Bed", new Vector3(1.8f, 0f, -1.3f));
            AddBedNamed(room, m, "Bed B", new Vector3(5.8f, 0f, -1.3f));
            AddScreen(room, m, new Vector3(0.48f, 0f, -4.6f));
            AddTable(room, m, new Vector3(-5.0f, 0f, -6.6f));
            Movable(AddWardrobe(room, m, new Vector3(-4.0f, 0f, -0.6f)));
            AddDrape(ctx, m, AddPullCord(room, m, "PullCord X", new Vector3(-4.0f, 0f, -0.4f), 1.2f), left: true);
            PlankOn(room, m, AddRope(room, m, "PullRope", new Vector3(7.5f, 0f, -0.6f), 7.33f), "Plank", new Vector3(5.0f, 7.11f, -1.0f));
            Save(RoomPaths[19]);
        }
    }
}
