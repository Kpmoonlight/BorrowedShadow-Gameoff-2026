using UnityEngine;
using static BorrowedShadow.EditorTools.RoomArt;

namespace BorrowedShadow.EditorTools
{
    /// <summary>
    /// Rooms 2-5 in the Room 01 style: the shared shell (<see cref="RoomArt.Shell"/>) plus each room's own
    /// wall colour, rug and a little story in the side bays. Everything here is scenery: no wall shadow, no clicks,
    /// and it all stays outside the shadow stage (|x| > 8.36).
    /// </summary>
    public static class RoomFurnishings
    {
        public static void Apply(GameController game, string sceneName)
        {
            LastKit = null;
            switch (sceneName)
            {
                case "Room02": Storeroom(game); break;
                case "Room03": LivingRoom(game); break;
                case "Room04": Kitchen(game); break;
                case "Room05": CurtainRoom(game); break;
                // Rooms 6-15 reuse the four stories, each in its own wall colour and rug.
                case "Room06": LivingRoom(game, Palette("D9C7AE", "CAB79C", "8F8A72")); break;
                case "Room07": Storeroom(game, Palette("D3C2AA", "C4B29A", "7F8C93")); break;
                case "Room08": Kitchen(game, Palette("D8C3B4", "C9B3A4", "9A8378")); break;
                case "Room09": Storeroom(game, Palette("DDC6A8", "CEB698", "8D7E6A")); break;
                case "Room10": CurtainRoom(game, Palette("CDC4B6", "BEB4A6", "86808F")); break;
                case "Room11": LivingRoom(game, Palette("D2C2B0", "C3B2A0", "7D8A80")); break;
                case "Room12": CurtainRoom(game, Palette("D5BFAF", "C6AF9F", "8E7A86")); break;
                case "Room13": Kitchen(game, Palette("D7CDB2", "C8BEA2", "8C9480")); break;
                case "Room14": CurtainRoom(game, Palette("CEC0B8", "BFB1A9", "7C7F92")); break;
                case "Room15": LivingRoom(game, Palette("D6C4AC", "C7B49C", "8A8F7A")); break;
                case "Room16": Storeroom(game, Palette("D9C3A9", "CAB399", "86808A")); break;
                case "Room17": CurtainRoom(game, Palette("D3C3B3", "C4B3A3", "8C7F8E")); break;
                case "Room18": LivingRoom(game, Palette("CFC2B6", "C0B2A6", "7E8794")); break;
                case "Room19": CurtainRoom(game, Palette("CDBDB4", "BEADA4", "857A92")); break;
                case "Room20": CurtainRoom(game, Palette("DCC8AE", "CDB89E", "9B8276")); break;
            }
            if (LastKit != null) SideWindows(LastKit, game);
        }

        /// <summary>
        /// The side walls tell where the light can come from (2026-12-02, with the user): dawn and morning come in
        /// on the left, afternoon and dusk on the right. A side gets a window when its hours can reach the room, or
        /// when a curtain / blinds holds them back (the window is behind it); a side whose hours never come is a
        /// plain wall.
        /// </summary>
        static void SideWindows(Kit k, GameController game)
        {
            var room = game.roomRoot;
            var sun = game.sun;
            Window(k, room, "Curtain", -1, sun.minStage <= 1);
            Window(k, room, "Blinds", 1, sun.maxStage >= 3);
        }

        static void Window(Kit k, Transform room, string drape, int side, bool lightComesIn)
        {
            if (room.Find(drape)) SideWindow(k, room, drape, side);
            else if (lightComesIn) SideWindow(k, room, side < 0 ? "Morning" : "Evening", side, false);
        }

        static Style Palette(string wall, string bay, string rug) => new Style { wall = wall, bay = bay, rug = rug };

        static Quaternion Tilt(float x, float y, float z) => Quaternion.Euler(x, y, z);

        // ---------- Room 2 · The Rope: a storeroom, all ropes and ladders ----------

        static void Storeroom(GameController game, Style style = null)
        {
            var k = Shell(game, style ?? Palette("DCC0A2", "CDB197", "A08C78"), "Storeroom furnishings");
            var g = k.decor;

            // left bay: a ladder leaning on the wall, hat boxes, a coil of rope on a peg
            const float lean = 9.2f;
            foreach (float x in new[] { -9.80f, -9.00f })
                Box(g, "Ladder rail", x, 3.25f, -0.68f, 0.09f, 6.6f, 0.09f, k.oak).transform.localRotation = Tilt(lean, 0, 0);
            for (int i = 1; i <= 9; i++)
            {
                float t = i / 10f;
                Box(g, "Ladder rung", -9.40f, 6.5f * t, -1.2f + 1.05f * t, 0.82f, 0.06f, 0.07f, k.oak);
            }
            Tube(g, "Hat box", -10.55f, 0.24f, -0.75f, 0.78f, 0.24f, 0.78f, k.clay);
            Tube(g, "Hat box lid", -10.55f, 0.50f, -0.75f, 0.82f, 0.03f, 0.82f, k.linen);
            Tube(g, "Hat box", -10.55f, 0.72f, -0.75f, 0.60f, 0.19f, 0.60f, k.linen);
            Tube(g, "Hat box lid", -10.55f, 0.93f, -0.75f, 0.64f, 0.03f, 0.64f, k.blue);
            Oval(g, "Peg", -10.45f, 4.95f, -0.08f, 0.10f, 0.10f, 0.16f, k.brass);
            Tube(g, "Rope coil", -10.45f, 4.55f, -0.07f, 0.78f, 0.05f, 0.78f, k.jute).transform.localRotation = Tilt(90, 0, 0);
            Tube(g, "Coil hole", -10.45f, 4.55f, -0.13f, 0.40f, 0.02f, 0.40f, k.bayWall).transform.localRotation = Tilt(90, 0, 0);

            // right bay: a shelf of jars, a basket with a folded blanket, a sprig
            Box(g, "Wall shelf", 9.73f, 3.40f, -0.24f, 2.2f, 0.08f, 0.46f, k.oak);
            foreach (float x in new[] { 8.95f, 10.5f })
                Box(g, "Shelf bracket", x, 3.22f, -0.14f, 0.06f, 0.30f, 0.26f, k.brass);
            float[] jarX = { 9.0f, 9.45f, 9.92f, 10.36f };
            float[] jarH = { 0.50f, 0.34f, 0.24f, 0.44f };
            Material[] jarM = { k.sage, k.linen, k.brass, k.clay };
            for (int i = 0; i < jarX.Length; i++)
            {
                Tube(g, "Jar", jarX[i], 3.44f + jarH[i] / 2, -0.24f, 0.30f, jarH[i] / 2, 0.30f, jarM[i]);
                Tube(g, "Jar lid", jarX[i], 3.45f + jarH[i], -0.24f, 0.32f, 0.03f, 0.32f, k.walnut);
            }
            Tube(g, "Woven basket", 9.55f, 0.30f, -1.0f, 1.05f, 0.30f, 0.8f, k.jute);
            Box(g, "Folded blanket", 9.55f, 0.64f, -1.0f, 0.9f, 0.12f, 0.6f, k.quilt);
            Sprig(k, 9.73f, 6.1f, 0.9f);
        }

        // ---------- Room 3 · Dusk: a living room for the evening ----------

        static void LivingRoom(GameController game, Style style = null)
        {
            var k = Shell(game, style ?? Palette("D6B8A6", "C7A898", "9B7F86"), "Living room furnishings");
            var g = k.decor;

            // left bay: an armchair under a floor lamp
            const float cx = -9.55f, cz = -1.45f;
            Box(g, "Armchair seat", cx, 0.55f, cz, 1.3f, 0.42f, 1.0f, k.quilt);
            Box(g, "Armchair back", cx, 1.22f, cz + 0.42f, 1.3f, 1.05f, 0.24f, k.quilt);
            foreach (float s in new[] { -1f, 1f })
            {
                Box(g, "Armchair arm", cx + s * 0.6f, 0.95f, cz, 0.22f, 0.40f, 1.0f, k.quilt);
                foreach (float d in new[] { -0.38f, 0.38f })
                    Box(g, "Chair leg", cx + s * 0.52f, 0.17f, cz + d, 0.08f, 0.34f, 0.08f, k.walnut);
            }
            Oval(g, "Cushion", cx + 0.2f, 0.98f, cz + 0.1f, 0.55f, 0.42f, 0.18f, k.linen).transform.localRotation = Tilt(-12, 0, 8);
            Tube(g, "Lamp foot", -10.70f, 0.04f, -0.38f, 0.50f, 0.04f, 0.50f, k.brass);
            Box(g, "Lamp pole", -10.70f, 1.65f, -0.38f, 0.06f, 3.2f, 0.06f, k.brass);
            Tube(g, "Lamp shade", -10.70f, 3.35f, -0.38f, 0.72f, 0.26f, 0.72f, k.linen);

            // right bay: a sideboard with a radio and a vase of stems, a sprig above
            Box(g, "Sideboard", 9.73f, 0.58f, -0.5f, 2.3f, 1.0f, 0.9f, k.walnut);
            Box(g, "Sideboard top", 9.73f, 1.12f, -0.5f, 2.4f, 0.08f, 0.96f, k.oak);
            foreach (float x in new[] { 9.17f, 10.29f })
            {
                Box(g, "Cupboard door", x, 0.62f, -0.96f, 1.02f, 0.78f, 0.03f, k.plum);
                Oval(g, "Knob", x + (x < 9.73f ? 0.38f : -0.38f), 0.66f, -0.99f, 0.07f, 0.07f, 0.05f, k.brass);
            }
            Box(g, "Radio", 9.25f, 1.38f, -0.55f, 0.78f, 0.44f, 0.34f, k.clay);
            Box(g, "Radio grille", 9.12f, 1.38f, -0.73f, 0.40f, 0.30f, 0.02f, k.linen);
            Tube(g, "Radio dial", 9.48f, 1.38f, -0.73f, 0.16f, 0.01f, 0.16f, k.brass).transform.localRotation = Tilt(90, 0, 0);
            Tube(g, "Vase", 10.25f, 1.42f, -0.5f, 0.26f, 0.22f, 0.26f, k.sage);
            for (int i = 0; i < 3; i++)
            {
                float a = (i - 1) * 14f;
                var stem = Box(g, "Stem", 10.25f + (i - 1) * 0.1f, 1.95f, -0.5f, 0.02f, 0.75f, 0.02f, k.green);
                stem.transform.localRotation = Tilt(0, 0, -a);
                Oval(g, "Bud", 10.25f + (i - 1) * 0.19f, 2.33f - Mathf.Abs(i - 1) * 0.03f, -0.5f, 0.09f, 0.12f, 0.09f, i == 1 ? k.rust : k.linen);
            }
            Sprig(k, 9.73f, 4.5f);
        }

        // ---------- Room 4 · Wait for the Sun: a kitchen nook ----------

        static void Kitchen(GameController game, Style style = null)
        {
            var k = Shell(game, style ?? Palette("D4CCAE", "C4BC9E", "8E9E86"), "Kitchen furnishings");
            var g = k.decor;

            // left bay: a dresser with plates on its open shelves
            const float hx = -9.73f;
            Box(g, "Dresser base", hx, 0.52f, -0.42f, 2.3f, 1.0f, 0.8f, k.blue);
            Box(g, "Dresser counter", hx, 1.06f, -0.42f, 2.4f, 0.08f, 0.86f, k.oak);
            foreach (float x in new[] { hx - 0.58f, hx + 0.58f })
            {
                Box(g, "Dresser door", x, 0.55f, -0.83f, 1.0f, 0.76f, 0.03f, k.blue);
                Oval(g, "Knob", x + (x < hx ? 0.36f : -0.36f), 0.6f, -0.86f, 0.07f, 0.07f, 0.05f, k.brass);
            }
            foreach (float s in new[] { -1f, 1f })
                Box(g, "Dresser side", hx + s * 1.1f, 2.45f, -0.2f, 0.08f, 2.7f, 0.36f, k.oak);
            Box(g, "Dresser crown", hx, 3.84f, -0.2f, 2.36f, 0.09f, 0.40f, k.oak);
            for (int shelf = 0; shelf < 2; shelf++)
            {
                float y = 1.95f + shelf * 0.95f;
                Box(g, "Dresser shelf", hx, y, -0.2f, 2.14f, 0.05f, 0.36f, k.oak);
                for (int p = 0; p < 4; p++)
                {
                    var plate = Tube(g, "Plate", hx - 0.72f + p * 0.48f, y + 0.24f, -0.12f, 0.42f, 0.015f, 0.42f, p % 2 == 0 ? k.linen : k.sage);
                    plate.transform.localRotation = Tilt(78, 0, 0);
                }
            }
            for (int c = 0; c < 3; c++)
                Tube(g, "Cup", hx - 0.5f + c * 0.5f, 1.2f, -0.55f, 0.18f, 0.09f, 0.18f, c == 1 ? k.clay : k.linen);

            // right bay: a tall potted plant, a stool with a fruit bowl, a clock
            Tube(g, "Big pot", 10.3f, 0.36f, -0.8f, 0.72f, 0.36f, 0.72f, k.rust);
            Box(g, "Plant trunk", 10.3f, 1.7f, -0.8f, 0.05f, 2.2f, 0.05f, k.walnut);
            for (int i = 0; i < 9; i++)
            {
                float side = i % 2 == 0 ? 1 : -1;
                var leaf = Oval(g, "Fiddle leaf", 10.3f + side * 0.22f, 1.25f + i * 0.24f, -0.8f + (i % 3 - 1) * 0.1f,
                    0.42f, 0.26f, 0.08f, k.green);
                leaf.transform.localRotation = Tilt(0, 0, side * 28f);
            }
            Tube(g, "Stool seat", 9.05f, 0.95f, -1.5f, 0.62f, 0.04f, 0.62f, k.oak);
            foreach (float a in new[] { 45f, 135f, 225f, 315f })
            {
                float r = a * Mathf.Deg2Rad;
                Box(g, "Stool leg", 9.05f + Mathf.Cos(r) * 0.2f, 0.46f, -1.5f + Mathf.Sin(r) * 0.2f, 0.05f, 0.92f, 0.05f, k.oak);
            }
            Oval(g, "Fruit bowl", 9.05f, 1.06f, -1.5f, 0.52f, 0.16f, 0.52f, k.linen);
            Oval(g, "Pear", 8.96f, 1.17f, -1.5f, 0.15f, 0.19f, 0.15f, k.brass);
            Oval(g, "Apple", 9.15f, 1.15f, -1.45f, 0.15f, 0.14f, 0.15f, k.clay);
            Tube(g, "Clock rim", 9.73f, 5.4f, -0.08f, 0.82f, 0.05f, 0.82f, k.walnut).transform.localRotation = Tilt(90, 0, 0);
            Tube(g, "Clock face", 9.73f, 5.4f, -0.14f, 0.70f, 0.01f, 0.70f, k.linen).transform.localRotation = Tilt(90, 0, 0);
            Box(g, "Hour hand", 9.73f, 5.5f, -0.16f, 0.035f, 0.2f, 0.01f, k.walnut);
            Box(g, "Minute hand", 9.81f, 5.4f, -0.165f, 0.27f, 0.025f, 0.01f, k.walnut).transform.localRotation = Tilt(0, 0, 20);
        }

        // ---------- Room 5 · The Curtain: the morning comes in through the side window ----------

        static void CurtainRoom(GameController game, Style style = null)
        {
            var k = Shell(game, style ?? Palette("CFBFB3", "C0B0A6", "7E8296"), "Curtain room furnishings");
            var g = k.decor;
            var room = game.roomRoot;


            // left bay, back wall: a chest of drawers with a candle
            const float dx = -9.65f;
            Box(g, "Chest", dx, 0.78f, -0.38f, 1.7f, 1.48f, 0.66f, k.plum);
            Box(g, "Chest top", dx, 1.56f, -0.38f, 1.8f, 0.07f, 0.72f, k.oak);
            for (int d = 0; d < 3; d++)
            {
                float y = 0.36f + d * 0.44f;
                Box(g, "Drawer front", dx, y, -0.72f, 1.52f, 0.36f, 0.03f, k.plum);
                Oval(g, "Drawer pull", dx, y, -0.75f, 0.14f, 0.06f, 0.05f, k.brass);
            }
            Tube(g, "Candle holder", dx + 0.45f, 1.63f, -0.4f, 0.24f, 0.03f, 0.24f, k.brass);
            Tube(g, "Candle", dx + 0.45f, 1.83f, -0.4f, 0.09f, 0.18f, 0.09f, k.linen);
            Box(g, "Folded scarf", dx - 0.35f, 1.63f, -0.4f, 0.6f, 0.07f, 0.4f, k.teal);

            // right bay: a coat stand with a scarf and a hat, a sprig on the wall
            const float sx = 10.25f, sz = -1.1f;
            Box(g, "Coat stand pole", sx, 1.15f, sz, 0.07f, 2.3f, 0.07f, k.walnut);
            foreach (float a in new[] { 0f, 120f, 240f })
                Box(g, "Coat stand foot", sx + Mathf.Cos(a * Mathf.Deg2Rad) * 0.22f, 0.05f, sz + Mathf.Sin(a * Mathf.Deg2Rad) * 0.22f,
                    0.48f, 0.05f, 0.06f, k.walnut).transform.localRotation = Tilt(0, -a, 0);
            Oval(g, "Hook", sx - 0.13f, 2.15f, sz, 0.12f, 0.06f, 0.06f, k.brass);
            Oval(g, "Hook", sx + 0.13f, 2.15f, sz, 0.12f, 0.06f, 0.06f, k.brass);
            Box(g, "Hung scarf", sx - 0.17f, 1.55f, sz - 0.04f, 0.18f, 1.1f, 0.05f, k.teal).transform.localRotation = Tilt(0, 0, 4);
            Oval(g, "Hat", sx + 0.05f, 2.36f, sz, 0.52f, 0.12f, 0.52f, k.quilt);
            Oval(g, "Hat crown", sx + 0.05f, 2.46f, sz, 0.30f, 0.22f, 0.30f, k.quilt);
            Sprig(k, 9.5f, 4.7f);
        }
    
        /// <summary>
        /// The drape hangs against a side wall (left: curtain, keeps the morning out; right: blinds, keep the evening out),
        /// over a tall window, so the light it holds back is visible. Pulling its rope draws it aside.
        /// </summary>
        static void SideWindow(Kit k, Transform room, string name, int side, bool withDrape = true)
        {
            var g = k.decor;
            var drape = withDrape ? room.Find(name) : null;
            if (withDrape && !drape) return;
            if (drape)
            {
                float drapeX = side * 10.75f;
                var rod = room.Find(name + "Rod");
                drape.localPosition = new Vector3(drapeX, drape.localPosition.y, drape.localPosition.z);
                if (rod) rod.localPosition = new Vector3(drapeX, rod.localPosition.y, rod.localPosition.z);
                foreach (var mech in room.GetComponentsInChildren<Mechanism>())
                    for (int i = 0; i < mech.motions.Length; i++)
                        if (mech.motions[i].target == drape)
                            mech.motions[i].toLocalPosition.x = drapeX;
            }
            FurnitureModels.WindowPart(g, name + " window frame", "Casement", new Vector3(side * 11.06f, 5.1f, -4.75f),
                new Vector3(1.86f, 1.24f, 0.8f), side * 90);
            Part(g, name + " window view", PrimitiveType.Quad, new Vector3(side * 10.99f, 5.1f, -4.75f), new Vector3(4.0f, 4.4f, 1), k.sky)
                .transform.localRotation = Tilt(0, side * 90, 0);
        }
    }
}
