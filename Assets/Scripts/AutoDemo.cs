using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Only runs when the game is started with -autodemo. Plays every room with a known solution,
    /// through the real input, physics and shadow code, takes screenshots and writes report.txt.
    /// Each room presses Enter at the end, so one run walks through the whole game.
    /// Usage: BorrowedShadow.exe -autodemo -shotdir "C:\some\folder"
    /// </summary>
    public class AutoDemo : MonoBehaviour
    {
        public string scenario = "room01";
        public GameController game;
        public SunController sun;
        public RoomEditor editor;
        public ShadowWall shadowWall;
        public ShadowPlayer player;
        public Transform roomRoot;

        /// <summary>True while an auto-demo run is going; progress is not saved then.</summary>
        public static bool Active;
        bool uiShotsOnly;

        /// <summary>-uishots: a quick look at the in-game UI (room view, shadow view, win banner), then quit.</summary>
        IEnumerator RunUiShots()
        {
            yield return new WaitForSeconds(1.2f);
            var shelf = roomRoot.Find("Shelf");
            var shelfPiece = shelf != null ? shelf.GetComponent<Furniture>() : null;
            var handle = RoomEditor.HandleOf(shelfPiece);
            GameInput.BotMouseActive = true;
            // the body of the bookshelf is not something to hold: nothing happens there
            if (shelf != null) GameInput.BotMousePosition = game.cam.WorldToScreenPoint(shelf.position + Vector3.up * 2.5f);
            yield return new WaitForSeconds(0.3f);
            if (handle != null)
                Check(editor.Hovered == null && GameCursor.Current == GameCursor.Look.Idle, "pointing at the bookshelf itself does nothing (" + GameCursor.Current + ")");
            // its cloth handle is: the name label shows and the cursor turns to "hover"
            if (handle != null) GameInput.BotMousePosition = game.cam.WorldToScreenPoint(handle.GrabPoint);
            yield return new WaitForSeconds(0.4f);
            Check(GameCursor.Shown && GameCursor.Current == GameCursor.Look.Hover, "cursor shows 'hover' over the bookshelf's handle (" + GameCursor.Current + ")");
            yield return Shot("ui_1_room");
            // hold it and pull to the left: the cursor grabs and the handle stretches toward the hand
            GameInput.BotMousePress();
            yield return null;
            yield return null;
            Vector2 from = GameInput.BotMousePosition;
            int frame = 0;
            for (int i = 1; i <= 12; i++) // a frame-by-frame record of the pull, for a look at the handle
            {
                GameInput.BotMousePosition = from + new Vector2(-28f * i, 4f * i);
                yield return Shot($"rope_{frame++:00}");
            }
            Check(GameCursor.Current == GameCursor.Look.Grab, "cursor shows 'grab' while dragging (" + GameCursor.Current + ")");
            if (handle != null) Check(handle.Held, "dragging holds the bookshelf by its handle");
            yield return Shot("ui_1b_cursor_grab");
            GameInput.BotMouseHeld = false;
            for (int i = 0; i < 10; i++) yield return Shot($"rope_{frame++:00}");
            yield return new WaitForSeconds(0.5f);
            // over bare wall: back to idle
            GameInput.BotMousePosition = new Vector2(Screen.width * 0.5f, Screen.height * 0.88f);
            yield return new WaitForSeconds(0.3f);
            Check(GameCursor.Current == GameCursor.Look.Idle, "cursor goes back to 'idle' over the bare wall (" + GameCursor.Current + ")");
            yield return Shot("ui_1c_cursor_idle");
            GameInput.BotMousePosition = new Vector2(5f, 5f);
            yield return ToWall();
            Check(!GameCursor.Shown, "cursor is hidden while playing the shadow");
            yield return Shot("ui_2_wall");
            GameInput.BotActive = true;
            // close to the corner: the slit brightens, the paper stays down
            player.Teleport(game.windowRect.center + new Vector2(game.windowRect.center.x < 0f ? 1.6f : -1.6f, 0.2f));
            yield return new WaitForSeconds(0.25f);
            yield return Shot("ui_2b_near_goal");
            // touch it, and record the exit frame by frame: the corner opens, the kid hops in, the page turns
            player.Teleport(game.windowRect.center);
            for (int i = 0; i < 40 && !game.ExitReady; i++) yield return Shot($"goal_{i:00}");
            float waited = 0f;
            while (!game.ExitReady && waited < 6f) { waited += Time.deltaTime; yield return null; }
            Check(game.ExitReady, "after the win the page turns and settles");
            yield return Shot("ui_3_won");
            Application.Quit();
        }

        string shotDir;
        string reportPath;
        int failures;
        bool lastJumpOk;

        void Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool run = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-autodemo") run = true;
                if (args[i] == "-uishots") { run = true; uiShotsOnly = true; }
                if (args[i] == "-shotdir" && i + 1 < args.Length) shotDir = args[i + 1];
            }
            if (!run) return;
            if (string.IsNullOrEmpty(shotDir)) shotDir = Path.Combine(Application.dataPath, "..", "AutoDemo");
            Directory.CreateDirectory(shotDir);
            reportPath = Path.Combine(shotDir, "report.txt");
            Active = true;
            GameInput.ResetBot();

            switch (scenario)
            {
                case "room01": StartCoroutine(uiShotsOnly ? RunUiShots() : RunRoom01()); break; // the menu starts a fresh report
                case "room02": StartCoroutine(RunRoom02()); break;
                case "room03": StartCoroutine(RunRoom03()); break;
                case "room04": StartCoroutine(RunRoom04()); break;
                case "room05": StartCoroutine(RunRoom05()); break;
                case "room06": StartCoroutine(RunRoom06()); break;
                case "room07": StartCoroutine(RunRoom07()); break;
                case "room08": StartCoroutine(RunRoom08()); break;
                case "room09": StartCoroutine(RunRoom09()); break;
                case "room10": StartCoroutine(RunRoom10()); break;
                case "room11": StartCoroutine(RunRoom11()); break;
                case "room12": StartCoroutine(RunRoom12()); break;
                case "room13": StartCoroutine(RunRoom13()); break;
                case "room14": StartCoroutine(RunRoom14()); break;
                case "room15": StartCoroutine(RunRoom15()); break;
                case "room16": StartCoroutine(RunRoom16()); break;
                case "room17": StartCoroutine(RunRoom17()); break;
                case "room18": StartCoroutine(RunRoom18()); break;
                case "room19": StartCoroutine(RunRoom19()); break;
                case "room20": StartCoroutine(RunRoom20()); break;
            }
        }

        // ---------- Room 01: stairs of shadows ----------

        IEnumerator RunRoom01()
        {
            Log("== Room 01");
            yield return new WaitForSeconds(1.0f);
            var music = MusicPlayer.Instance.CurrentClip;
            Check(music != null && music.name.Contains("Chill 1"), "level music starts with Chill 1 (" + (music != null ? music.name : "none") + ")");
            yield return Shot("room01_1_start");

            yield return DragTest();

            // Solution: low sun from the left, table and shelf pushed against the wall beside the bed.
            sun.SetStage(0, true);
            // Crate dropped right where the shadow is standing: it is squeezed out sideways, never lifted on top.
            Place("Crate", new Vector3(-7.0f, 0f, -0.7f));
            Place("Table", new Vector3(0.25f, 0f, -0.8f));
            Place("Shelf", new Vector3(2.5f, 0f, -0.5f));
            yield return null;
            shadowWall.Recompute();
            yield return new WaitForSeconds(0.3f);
            yield return Shot("room01_2_arranged");

            yield return ToWall();
            TopOf("Crate", "Box", out float crateTop, out _, out _);
            yield return new WaitForSeconds(0.3f);
            float feetNow = player.WorldBounds.min.y;
            Check(feetNow < crateTop - 0.3f, $"a shadow landing on the kid does not lift it on top (feet {feetNow:F2}, crate top {crateTop:F2})");
            yield return Shot("room01_3_wall");

            GameInput.BotActive = true;
            yield return JumpTest("ground -> table", null, "Table", "Top", false);
            yield return JumpTest("table -> shelf", "Table/Top", "Shelf", "Body", false);
            yield return Step("shelf -> the doorstep", "Shelf", "DOORSTEP", true);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("room01_4_won");
            yield return NextRoomOrQuit("room01");
        }

        // ---------- Rooms 02-15 (redesigned 2026-11-30, ArtSource/Levels/level_plan.md) ----------
        // Each room: the furniture goes where the plan puts it, ropes are pulled with the bot mouse, then the kid
        // climbs segment by segment: every jump, every grab of a rope's shadow and every hop off it is played
        // through the real input and physics (each segment starts from where the plan says to stand).

        PullRope Rope(string name) => roomRoot.Find(name).GetComponent<PullRope>();

        /// <summary>Stand on top of a shadow at x.</summary>
        IEnumerator StandOn(string furniture, string part, float x)
        {
            TopOf(furniture, part, out float top, out _, out _);
            player.Teleport(new Vector2(x, top + player.Size.y * 0.5f + 0.03f));
            yield return new WaitForSeconds(0.4f);
        }

        IEnumerator StandAt(string furniture, string part, float x)
        {
            if (furniture == null)
            {
                player.Teleport(new Vector2(x, player.Size.y * 0.5f + 0.02f));
                yield return new WaitForSeconds(0.4f);
            }
            else yield return StandOn(furniture, part, x);
        }

        /// <summary>From the shadow world: back to the room, turn the sun, back into the shadow. The kid stays put.</summary>
        IEnumerator TurnSun(int stage, string roomShot = null)
        {
            yield return ToRoom();
            sun.SetStage(stage);
            yield return new WaitForSeconds(1.3f);
            if (roomShot != null) yield return Shot(roomShot);
            yield return ToWall();
            GameInput.BotActive = true;
        }

        IEnumerator Begin(string scene)
        {
            Log("== " + scene);
            yield return new WaitForSeconds(1.0f);
            string name = scene.ToLowerInvariant().Replace(" ", "");
            Thumb(name);
            yield return Shot(name + "_1_start");
        }

        /// <summary>The room as it starts, through the room camera only (no HUD, no wall preview): the level-select picture.</summary>
        void Thumb(string room)
        {
            var rt = RenderTexture.GetTemporary(784, 441, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var cam = game.cam;
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(784, 441, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 784, 441), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(Path.Combine(shotDir, room + "_thumb.png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        IEnumerator IntoTheWall(string shot)
        {
            yield return ToWall();
            GameInput.BotActive = true;
            if (shot != null) yield return Shot(shot);
        }

        /// <summary>Jump from a top (or the floor) at x, toward dir (0 = straight up), holding W until the kid holds a rope's shadow.</summary>
        IEnumerator GrabLadder(string label, string furniture, string part, float x, int dir, float holdJump = 1f, float runFrom = float.NaN, bool jump = true, bool expect = true)
        {
            if (float.IsNaN(runFrom)) yield return StandAt(furniture, part, x);
            else
            {
                // a run-up: start further back and take off at x already at full speed
                yield return StandAt(furniture, part, runFrom);
                GameInput.BotMove = dir;
                float r = 0f;
                while (r < 2f && (dir > 0 ? player.transform.position.x < x : player.transform.position.x > x)) { r += Time.deltaTime; yield return null; }
            }
            // the rope shadow it jumps for: the nearest one that way
            float ladderX = float.NaN, best = float.MaxValue;
            foreach (var r in player.Ladders)
            {
                float dx = r.center.x - x;
                if (dir != 0 && Mathf.Sign(dx) != dir && Mathf.Abs(dx) > 0.3f) continue;
                if (Mathf.Abs(dx) < best) { best = Mathf.Abs(dx); ladderX = r.center.x; }
            }
            GameInput.BotMove = dir;
            GameInput.BotJumpHeld = jump;
            GameInput.BotClimb = jump ? 0f : 1f;
            if (jump) GameInput.BotQueueJump();
            float t = 0f;
            while (t < 1.4f && !player.Climbing)
            {
                t += Time.deltaTime;
                if (t > holdJump) GameInput.BotJumpHeld = false;
                if (t > 0.06f) GameInput.BotClimb = 1f; // W after the take-off, or the jump would throw it straight off the rope
                // like a player: let go of the direction once over the rope, and take it at the top of the jump
                if (!float.IsNaN(ladderX) && Mathf.Abs(player.transform.position.x - ladderX) < 0.15f) GameInput.BotMove = 0f;
                yield return null;
            }
            GameInput.BotMove = 0f;
            GameInput.BotJumpHeld = false;
            GameInput.BotClimb = 0f;
            Vector3 p = player.transform.position;
            if (expect) Check(player.Climbing, label + (player.Climbing ? "" : $" (missed, at {p.x:F2},{p.y:F2})"));
            else Check(!player.Climbing, label + (player.Climbing ? $" (it worked, at {p.x:F2},{p.y:F2})" : ""));
            yield return new WaitForSeconds(0.1f);
        }

        /// <summary>Climb (or slide) along the rope's shadow until the kid's centre is at y.</summary>
        IEnumerator ClimbTo(float centreY)
        {
            float t = 0f;
            while (player.Climbing && t < 5f)
            {
                float y = player.transform.position.y;
                if (Mathf.Abs(y - centreY) < 0.05f) break;
                GameInput.BotClimb = y < centreY ? 1f : -1f;
                t += Time.deltaTime;
                yield return null;
            }
            GameInput.BotClimb = 0f;
            yield return new WaitForSeconds(0.15f);
            float now = player.transform.position.y;
            bool ok = player.Climbing && Mathf.Abs(now - centreY) < 0.15f;
            string ladders = "";
            if (!ok) foreach (var r in player.Ladders) ladders += $" [x {r.center.x:F2}, y {r.yMin:F2}..{r.yMax:F2}]";
            Check(ok, $"climb the rope's shadow to {centreY:F2} (at {now:F2})" + (ok ? "" : " ladders" + ladders));
        }

        IEnumerator ReleaseJump(float after)
        {
            yield return new WaitForSeconds(after);
            GameInput.BotJumpHeld = false;
        }

        /// <summary>Jump from wherever the kid is (on a rope's shadow or a top) toward dir, landing on a top or reaching the fold.</summary>
        IEnumerator LeaveLadder(string label, int dir, string toFurniture, string toPart, bool expectWin, float hold = 1f)
        {
            GameInput.BotMove = dir;
            GameInput.BotJumpHeld = true;
            GameInput.BotQueueJump();
            if (hold < 1f) StartCoroutine(ReleaseJump(hold));
            yield return WatchJump(toFurniture, toPart, expectWin, dir);
            Check(lastJumpOk, label);
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator Hop(string label, string furniture, string part, float x, int dir, string toFurniture, string toPart, bool expectWin, float hold = 1f, float runFrom = float.NaN)
        {
            if (float.IsNaN(runFrom)) yield return StandAt(furniture, part, x);
            else
            {
                // a run-up: start further back and take off at x already at full speed
                yield return StandAt(furniture, part, runFrom);
                GameInput.BotMove = dir;
                float r = 0f;
                while (r < 2f && (dir > 0 ? player.transform.position.x < x : player.transform.position.x > x)) { r += Time.deltaTime; yield return null; }
            }
            yield return LeaveLadder(label, dir, toFurniture, toPart, expectWin, hold);
        }

        IEnumerator Pull(string rope, string shot = null) => JumpAndPull(Rope(rope), shot);

        /// <summary>A rope whose handle is hidden inside a piece of furniture cannot be taken with the mouse.</summary>
        IEnumerator CannotGrab(string ropeName, string what)
        {
            var rope = Rope(ropeName);
            GameInput.BotMouseActive = true;
            GameInput.BotMousePosition = game.cam.WorldToScreenPoint(rope.ropeRoot.position + Vector3.up * .3f);
            yield return null;
            yield return null;
            Check(editor.HoveredRope != rope, what);
            GameInput.BotMousePosition = new Vector2(5f, 5f);
            GameInput.BotMouseActive = false;
        }

        IEnumerator Won(string room)
        {
            yield return new WaitForSeconds(0.3f);
            yield return Shot(room + "_won");
            yield return NextRoomOrQuit(room);
        }

        // (rooms 2-14: see the level_plan_v3 runs below)

        // ---------- level_plan_v3 (2026-12-02): rooms 2-14 ----------
        // Routes are written as hops between named tops ("Table", "Plank B", "Wardrobe Divider", "DOORSTEP"; null = the
        // floor) and ropes; take-off points are worked out from the real shadows, so the scripts survive small re-tunes.

        static string PartOf(string piece) =>
            piece.StartsWith("Table") ? "Top" : piece.StartsWith("Crate") ? "Box" : piece.StartsWith("Plank") ? "Board" :
            piece.StartsWith("Bed") ? "Frame" : "Body";

        GoalDoor Door => FindAnyObjectByType<GoalDoor>();

        /// <summary>The top to stand on: a shadow's top edge, the doorstep, or the floor (null).</summary>
        bool Top(string piece, out float y, out float left, out float right)
        {
            if (piece == null) { y = 0f; left = -8f; right = 8f; return true; }
            if (piece == "DOORSTEP")
            {
                var d = Door;
                y = d.DoorstepTop; left = d.Centre.x - GoalDoor.StepWidth / 2f; right = d.Centre.x + GoalDoor.StepWidth / 2f;
                return true;
            }
            return TopOf(piece, PartOf(piece), out y, out left, out right);
        }

        /// <summary>The whole width of a shadow (to start from the floor clear of any overhang).</summary>
        void Span(string piece, out float left, out float right)
        {
            left = float.MaxValue; right = float.MinValue;
            var root = roomRoot.Find(piece);
            if (root == null) return;
            foreach (var caster in root.GetComponentsInChildren<ShadowCaster>())
            {
                var e = shadowWall.Find(caster);
                if (e == null) continue;
                foreach (var pt in e.points) { left = Mathf.Min(left, pt.x); right = Mathf.Max(right, pt.x); }
            }
        }

        /// <summary>Jump from one top to another (the floor: null; the goal: "DOORSTEP").</summary>
        IEnumerator Step(string label, string from, string to, bool win = false, bool shouldWork = true, float hold = -1f)
        {
            shadowWall.Recompute();
            Top(from, out float ya, out float la, out float ra);
            Top(to, out float yb, out float lb, out float rb);
            int dir = (lb + rb) / 2f > (la + ra) / 2f ? 1 : -1;
            float half = player.Size.y * .5f;
            float x;
            if (from == null)
            {
                // from the floor: walk up from the start side (the left), on floor that no shadow covers
                Span(to, out float sl, out float sr);
                dir = sl > -7.2f ? 1 : -1;
                x = dir > 0 ? Mathf.Min(lb, sl) - .75f : Mathf.Max(rb, sr) + .75f;
                string hitBy = null;
                bool Blocked(float px)
                {
                    foreach (var c in Physics2D.OverlapBoxAll(new Vector2(px, half + .06f), new Vector2(.5f, .84f), 0f))
                        if (!c.isTrigger && c.attachedRigidbody != player.GetComponent<Rigidbody2D>()) { hitBy = c.name; return true; }
                    return false;
                }
                for (int i = 0; i < 24 && Blocked(x) && Mathf.Abs(x) < 7.6f; i++) x -= dir * .25f;
                x = Mathf.Clamp(x, -7.6f, 7.6f);
                if (hitBy != null) Log($"      (floor start moved to {x:F2}: {hitBy} was in the way)");
                player.Teleport(new Vector2(x, half + .02f));
                yield return new WaitForSeconds(.35f);
            }
            else
            {
                // take off before the target's near edge (well before it when it is higher: room to rise beside it,
                // not under it), or from our own edge when dropping onto something lower
                float back = yb > ya + .6f ? 1.3f : .45f;
                float near = dir > 0 ? lb - back : rb + back;
                x = Mathf.Clamp(near, la + .2f, ra - .2f);
                if (yb < ya - .2f) x = dir > 0 ? ra - .25f : la + .25f;
                yield return StandOn(from, PartOf(from), x);
            }
            GameInput.BotMove = dir;
            GameInput.BotJumpHeld = true;
            GameInput.BotQueueJump();
            // like a player: a small hop down or up a little (no reason to jump into whatever hangs above)
            float gap = dir > 0 ? lb - x : x - rb;
            if (hold >= 0f) StartCoroutine(ReleaseJump(hold));
            else if (from != null && yb < ya + .8f && gap < 1.6f) StartCoroutine(ReleaseJump(yb < ya - .2f ? .08f : .16f));
            yield return WatchJump(to, to == "DOORSTEP" ? null : PartOf(to), win, dir);
            Check(lastJumpOk == shouldWork, label + (shouldWork ? "" : lastJumpOk ? " (it worked)" : ""));
            yield return new WaitForSeconds(.2f);
        }

        string onRope;

        /// <summary>From a top (or the floor) take hold of a rope's shadow.</summary>
        IEnumerator Climb(string label, string from, string rope)
        {
            shadowWall.Recompute();
            Rope(rope).LadderRect(shadowWall, out Rect r);
            Top(from, out float ya, out float la, out float ra);
            float x = Mathf.Clamp(r.center.x, la + .25f, ra - .25f);
            int dir = Mathf.Abs(x - r.center.x) < .25f ? 0 : (r.center.x > x ? 1 : -1);
            onRope = rope;
            yield return GrabLadder(label, from, from == null ? null : PartOf(from), x, dir, 1f, float.NaN, true);
        }

        /// <summary>Climb to a good height on the rope's shadow and jump off onto a top (or the doorstep).</summary>
        IEnumerator OffRope(string label, string to, bool win = false)
        {
            shadowWall.Recompute();
            Rope(onRope).LadderRect(shadowWall, out Rect r);
            Top(to, out float yb, out float lb, out float rb);
            float centre = Mathf.Clamp(yb + .85f, r.yMin + .3f, Mathf.Min(r.yMax, 10f) - .6f);
            yield return ClimbTo(centre);
            int dir = (lb + rb) / 2f > r.center.x ? 1 : -1;
            float feet = player.WorldBounds.min.y;
            float gap = dir > 0 ? lb - r.center.x : r.center.x - rb;
            yield return LeaveLadder(label, dir, to, to == "DOORSTEP" ? null : PartOf(to), win, yb < feet + .6f && gap < 1.6f ? .16f : 1f);
        }

        /// <summary>The kid waits where it stands; back in the room, furniture is moved (and the hour changed), then back.</summary>
        IEnumerator Rearrange(int stage, string shot, params (string piece, Vector3 at)[] moves)
        {
            yield return ToRoom();
            foreach (var (piece, at) in moves) Place(piece, at);
            if (stage >= 0) sun.SetStage(stage);
            yield return new WaitForSeconds(stage >= 0 ? 1.3f : .5f);
            if (shot != null) yield return Shot(shot);
            float feet = player.WorldBounds.min.y;
            yield return ToWall();
            GameInput.BotActive = true;
            Check(Mathf.Abs(player.WorldBounds.min.y - feet) < .15f, $"the kid kept its place while the room changed (feet {feet:F2})");
        }

        IEnumerator RunRoom02()
        {
            yield return Begin("Room 02");
            Place("Table", new Vector3(-3.0f, 0f, -1.0f));
            yield return Pull("PullRope", "room02_2_pull");
            yield return IntoTheWall("room02_3_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Climb("table -> the rope", "Table", "PullRope");
            yield return OffRope("rope -> plank", "Plank");
            yield return Step("plank -> the doorstep", "Plank", "DOORSTEP", true);
            yield return Won("room02");
        }

        IEnumerator RunRoom03()
        {
            yield return Begin("Room 03");
            Place("Table", new Vector3(-4.0f, 0f, -1.0f));
            yield return Pull("PullRope");
            yield return IntoTheWall("room03_2_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Climb("table -> the noon rope", "Table", "PullRope");
            yield return OffRope("rope -> plank", "Plank");
            yield return StandOn("Plank", "Board", 0.1f);
            yield return TurnSun(0, "room03_3_dawn_room");
            yield return Climb("plank -> the dawn rope", "Plank", "PullRope");
            yield return OffRope("rope -> the doorstep", "DOORSTEP", true);
            yield return Won("room03");
        }

        IEnumerator RunRoom04()
        {
            yield return Begin("Room 04");
            yield return Pull("PullRope", "room04_2_curtain");
            Check(sun.minStage == 0, "the curtain is open: dawn is allowed");
            Place("Table", new Vector3(-3.5f, 0f, -1.25f));
            Place("Shelf", new Vector3(-1.25f, 0f, -1.75f));
            sun.SetStage(0, true);
            yield return IntoTheWall("room04_3_dawn_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> shelf", "Table", "Shelf");
            yield return Climb("shelf -> the dawn rope", "Shelf", "PullRope");
            yield return OffRope("rope -> plank", "Plank");
            yield return Step("plank -> the doorstep", "Plank", "DOORSTEP", true);
            yield return Won("room04");
        }

        IEnumerator RunRoom05()
        {
            yield return Begin("Room 05");
            yield return Pull("PullRope");
            // first the habit from chapter 1: the wardrobe against the wall is too tall to climb from the table
            Place("Table", new Vector3(-2.6f, 0f, -0.8f));
            Place("Wardrobe", new Vector3(0.2f, 0f, -0.45f));
            yield return IntoTheWall("room05_2_flush_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the wardrobe against the wall is too tall", "Table", "Wardrobe", false, false);
            yield return Rearrange(-1, "room05_3_pushed_back", ("Wardrobe", new Vector3(0.2f, 0f, -1.5f)));
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the wardrobe, pushed back", "Table", "Wardrobe");
            yield return Climb("wardrobe -> the rope", "Wardrobe", "PullRope");
            yield return OffRope("rope -> plank", "Plank");
            yield return Step("plank -> the doorstep", "Plank", "DOORSTEP", true);
            yield return Won("room05");
        }

        IEnumerator RunRoom06()
        {
            yield return Begin("Room 06");
            Place("Shelf", new Vector3(-1.5f, 0f, -3.2f));
            Place("Shelf B", new Vector3(0.2f, 0f, -0.5f));
            yield return Pull("PullRope");
            yield return IntoTheWall("room06_2_wall");
            yield return Step("floor -> the shelf further back", null, "Shelf");
            yield return Step("-> the shelf by the wall", "Shelf", "Shelf B");
            yield return Climb("shelf -> the rope", "Shelf B", "PullRope");
            yield return OffRope("rope -> plank", "Plank");
            yield return Step("plank -> the doorstep", "Plank", "DOORSTEP", true);
            yield return Won("room06");
        }

        IEnumerator RunRoom07()
        {
            yield return Begin("Room 07");
            Place("Table", new Vector3(-2.2f, 0f, -0.7f));
            yield return Pull("PullRope");
            sun.SetStage(4, true);
            yield return IntoTheWall("room07_2_dusk_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the screen's dusk shadow", "Table", "Screen");
            yield return Climb("screen -> the rope", "Screen", "PullRope");
            yield return OffRope("rope -> plank", "Plank");
            yield return Step("plank -> the doorstep", "Plank", "DOORSTEP", true);
            yield return Won("room07");
        }

        IEnumerator RunRoom08()
        {
            yield return Begin("Room 08");
            Place("Table", new Vector3(-4.6f, 0f, -3.1f));
            Place("Shelf", new Vector3(-2.5f, 0f, -2.8f));
            Place("Wardrobe", new Vector3(-0.8f, 0f, -2.9f));
            yield return Pull("PullRope");
            sun.SetStage(0, true);
            yield return IntoTheWall("room08_2_dawn_wall");
            yield return Step("floor -> table (behind the beds)", null, "Table");
            yield return Step("table -> shelf", "Table", "Shelf");
            yield return Step("shelf -> wardrobe", "Shelf", "Wardrobe");
            yield return Climb("wardrobe -> the rope", "Wardrobe", "PullRope");
            yield return OffRope("rope -> the doorstep", "DOORSTEP", true);
            yield return Won("room08");
        }

        IEnumerator RunRoom09()
        {
            yield return Begin("Room 09");
            yield return Pull("PullRope", "room09_2_curtain");
            Check(sun.minStage == 0, "the curtain is open: dawn is allowed");
            Place("Crate", new Vector3(-4.5f, 0f, -1.0f));
            Place("Wardrobe", new Vector3(-0.9f, 0f, -2.9f));
            sun.SetStage(0, true);
            yield return IntoTheWall("room09_3_dawn_wall");
            yield return Step("floor -> crate", null, "Crate");
            yield return Step("crate -> the cabinet's dawn shadow", "Crate", "Cabinet");
            yield return Step("cabinet -> wardrobe", "Cabinet", "Wardrobe");
            yield return Climb("wardrobe -> the rope", "Wardrobe", "PullRope");
            yield return OffRope("rope -> the doorstep", "DOORSTEP", true);
            yield return Won("room09");
        }

        IEnumerator RunRoom10()
        {
            yield return Begin("Room 10");
            Place("Table", new Vector3(-3.4f, 0f, -0.8f));
            Place("Shelf", new Vector3(-1.6f, 0f, -2.2f));
            yield return IntoTheWall("room10_2_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> shelf", "Table", "Shelf");
            yield return Step("shelf -> the wardrobe's top", "Shelf", "Wardrobe Divider");
            yield return Rearrange(-1, "room10_3_carried_over", ("Shelf", new Vector3(3.9f, 0f, -0.5f)));
            yield return Step("down -> shelf", "Wardrobe Divider", "Shelf");
            yield return Step("shelf -> the doorstep", "Shelf", "DOORSTEP", true);
            yield return Won("room10");
        }

        IEnumerator RunRoom11()
        {
            yield return Begin("Room 11");
            yield return CannotGrab("PullCord X", "the rope's handle hides behind the bookshelf");
            Place("Table", new Vector3(-3.9f, 0f, -0.8f));
            Place("Shelf", new Vector3(-2.1f, 0f, -2.2f));
            yield return Pull("PullCord X", "room11_2_hidden_rope");
            yield return IntoTheWall("room11_3_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> shelf", "Table", "Shelf");
            yield return Step("shelf -> the wardrobe's top", "Shelf", "Wardrobe Divider");
            yield return Rearrange(-1, "room11_4_carried_over", ("Shelf", new Vector3(2.6f, 0f, -0.5f)));
            yield return Step("down -> shelf", "Wardrobe Divider", "Shelf");
            yield return Step("shelf -> the plank", "Shelf", "Plank");
            yield return Step("plank -> the doorstep", "Plank", "DOORSTEP", true);
            yield return Won("room11");
        }

        IEnumerator RunRoom12()
        {
            yield return Begin("Room 12");
            Place("Table", new Vector3(-5.4f, 0f, -0.8f));
            yield return IntoTheWall("room12_2_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the first cabinet", "Table", "Cabinet");
            yield return Rearrange(-1, null, ("Table", new Vector3(1.2f, 0f, -0.8f)));
            yield return Step("down -> table", "Cabinet", "Table");
            yield return Step("table -> the second cabinet", "Table", "Cabinet B");
            yield return Rearrange(-1, "room12_3_twice", ("Shelf", new Vector3(5.2f, 0f, -0.5f)));
            yield return Step("down -> shelf", "Cabinet B", "Shelf");
            yield return Step("shelf -> the doorstep", "Shelf", "DOORSTEP", true);
            yield return Won("room12");
        }

        IEnumerator RunRoom13()
        {
            yield return Begin("Room 13");
            Place("Table", new Vector3(-3.8f, 0f, -0.8f));
            Place("Shelf", new Vector3(-1.8f, 0f, -0.5f));
            yield return Pull("PullRope");
            yield return IntoTheWall("room13_2_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> shelf", "Table", "Shelf");
            yield return Climb("shelf -> rope A", "Shelf", "PullRope");
            yield return OffRope("rope A -> the high plank", "Plank");
            yield return StandOn("Plank", "Board", -3.4f);
            yield return ToRoom();
            yield return Pull("PullRope B", "room13_3_now_pull");
            yield return ToWall();
            GameInput.BotActive = true;
            // pulled early, plank B would have blocked the climb: it lies across rope A's shadow below the high plank
            shadowWall.Recompute();
            Rope("PullRope").LadderRect(shadowWall, out Rect ladder);
            TopOf("Plank B", "Board", out float qTop, out float ql, out float qr);
            TopOf("Plank", "Board", out float pTop, out _, out _);
            Check(ladder.center.x > ql && ladder.center.x < qr && qTop < pTop && qTop > ladder.yMin + .9f,
                $"plank B lies across rope A's shadow, under the high plank (rope x {ladder.center.x:F2}, plank B {ql:F2}..{qr:F2} at {qTop:F2})");
            yield return Step("high plank -> down onto plank B", "Plank", "Plank B");
            yield return Step("plank B -> the doorstep", "Plank B", "DOORSTEP", true);
            yield return Won("room13");
        }

        IEnumerator RunRoom14()
        {
            yield return Begin("Room 14");
            Place("Table", new Vector3(-5.0f, 0f, -0.8f));
            Place("Wardrobe", new Vector3(-3.1f, 0f, -2.0f));
            yield return IntoTheWall("room14_2_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the wardrobe, pushed back", "Table", "Wardrobe");
            yield return Step("wardrobe -> the fixed wardrobe's top", "Wardrobe", "Wardrobe Divider");
            yield return Rearrange(0, "room14_3_behind_the_beds", ("Wardrobe", new Vector3(0.3f, 0f, -2.9f)));
            yield return Step("down -> the wardrobe's dawn shadow", "Wardrobe Divider", "Wardrobe");
            yield return Step("wardrobe -> the doorstep", "Wardrobe", "DOORSTEP", true);
            yield return Won("room14");
        }

        IEnumerator RunRoom15()
        {
            yield return Begin("Room 15");
            yield return CannotGrab("PullCord X", "the bridge's rope hides behind the bookshelf");
            Place("Table", new Vector3(-3.9f, 0f, -0.8f));
            Place("Shelf", new Vector3(-2.1f, 0f, -2.2f));
            yield return Pull("PullCord X", "room15_2_hidden_rope");
            yield return Pull("PullRope");
            // the third rope (D) is left alone: its plank would come down right on top of the bridge
            yield return IntoTheWall("room15_3_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> shelf", "Table", "Shelf");
            yield return Step("shelf -> the wardrobe's top", "Shelf", "Wardrobe Divider");
            yield return Rearrange(-1, "room15_4_carried_over", ("Table", new Vector3(1.5f, 0f, -0.8f)), ("Shelf", new Vector3(3.6f, 0f, -0.5f)));
            yield return Step("down -> table", "Wardrobe Divider", "Table", false, true, .05f);
            yield return Step("table -> shelf", "Table", "Shelf");
            yield return Step("shelf -> the bridge", "Shelf", "Plank");
            yield return Step("bridge -> the high plank", "Plank", "Plank B");
            yield return Step("high plank -> the doorstep", "Plank B", "DOORSTEP", true);
            yield return Won("room15");
        }

        IEnumerator RunRoom16()
        {
            yield return Begin("Room 16");
            yield return Pull("PullRope", "room16_2_curtain");
            Check(sun.minStage == 0, "the curtain is open: dawn is allowed");
            Place("Table", new Vector3(-3.4f, 0f, -0.8f));
            sun.SetStage(0, true);
            yield return IntoTheWall("room16_3_dawn_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the screen's dawn shadow", "Table", "Screen");
            yield return Step("screen -> the wardrobe's top", "Screen", "Wardrobe Divider");
            yield return Rearrange(-1, "room16_4_table_over", ("Table", new Vector3(4.6f, 0f, -0.8f)));
            yield return Step("down -> table", "Wardrobe Divider", "Table");
            yield return Step("table -> the doorstep", "Table", "DOORSTEP", true);
            yield return Won("room16");
        }

        IEnumerator RunRoom17()
        {
            yield return Begin("Room 17");
            yield return Pull("PullRope");
            yield return Pull("PullRope B", "room17_2_blinds");
            Check(sun.maxStage == 4, "the blinds are up: dusk is allowed");
            sun.SetStage(2, true);
            yield return IntoTheWall("room17_3_noon_wall");
            // at noon the screen's shadow is low: over it to the table
            yield return Step("floor -> the screen's low noon shadow", null, "Screen");
            yield return Step("screen -> table", "Screen", "Table");
            yield return StandOn("Table", "Top", 2.6f);
            yield return TurnSun(0, "room17_4_dawn_room");
            yield return Step("table -> the screen's dawn shadow", "Table", "Screen");
            yield return Climb("screen -> rope A", "Screen", "PullRope");
            yield return OffRope("rope A -> plank", "Plank");
            yield return StandOn("Plank", "Board", 0.6f);
            yield return TurnSun(4, "room17_5_dusk_room");
            yield return Step("plank -> down onto the screen, walked left", "Plank", "Screen");
            yield return Climb("screen -> rope B", "Screen", "PullRope B");
            yield return OffRope("rope B -> the doorstep", "DOORSTEP", true);
            yield return Won("room17");
        }

        IEnumerator RunRoom18()
        {
            yield return Begin("Room 18");
            yield return Pull("PullRope");
            yield return Pull("PullRope B", "room18_2_both_open");
            Check(sun.minStage == 0 && sun.maxStage == 4, "curtain and blinds open: every hour is allowed");
            Place("Table", new Vector3(-4.0f, 0f, -0.8f));
            sun.SetStage(4, true);
            yield return IntoTheWall("room18_3_dusk_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the screen's dusk shadow", "Table", "Screen");
            yield return Step("screen -> the wardrobe's top", "Screen", "Wardrobe Divider");
            yield return TurnSun(0, "room18_4_dawn_room");
            yield return Step("down -> the same screen, now on the right", "Wardrobe Divider", "Screen");
            yield return Step("screen -> screen B", "Screen", "Screen B");
            yield return Step("screen B -> the doorstep", "Screen B", "DOORSTEP", true);
            yield return Won("room18");
        }

        IEnumerator RunRoom19()
        {
            yield return Begin("Room 19");
            yield return Pull("PullRope", "room19_2_curtain");
            yield return Pull("PullRope B");
            Place("Table", new Vector3(-5.0f, 0f, -0.8f));
            Place("Wardrobe", new Vector3(-3.1f, 0f, -2.0f));
            yield return IntoTheWall("room19_3_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the wardrobe, pushed back", "Table", "Wardrobe");
            yield return Step("wardrobe -> the fixed wardrobe's top", "Wardrobe", "Wardrobe Divider");
            yield return Rearrange(0, "room19_4_behind_the_beds", ("Wardrobe", new Vector3(1.4f, 0f, -2.9f)));
            yield return Step("down -> the wardrobe's dawn shadow (a low hop, under the plank)", "Wardrobe Divider", "Wardrobe", false, true, .2f);
            yield return Climb("wardrobe -> the rope", "Wardrobe", "PullRope B");
            yield return OffRope("rope -> plank", "Plank");
            yield return Step("plank -> the doorstep (a medium jump, no need to hit the ceiling)", "Plank", "DOORSTEP", true, true, .15f);
            yield return Won("room19");
        }

        IEnumerator RunRoom20()
        {
            yield return Begin("Room 20");
            yield return CannotGrab("PullCord X", "the curtain's cord hides behind the wardrobe");
            Place("Wardrobe", new Vector3(-6.4f, 0f, -4.0f));
            yield return Pull("PullCord X", "room20_2_hidden_curtain");
            Check(sun.minStage == 0, "the curtain is open: dawn is allowed");
            yield return Pull("PullRope");
            Place("Wardrobe", new Vector3(-3.1f, 0f, -2.0f));
            Place("Table", new Vector3(-5.0f, 0f, -0.8f));
            yield return IntoTheWall("room20_3_noon_wall");
            yield return Step("floor -> table", null, "Table");
            yield return Step("table -> the wardrobe, pushed back", "Table", "Wardrobe");
            yield return Step("wardrobe -> the fixed wardrobe's top", "Wardrobe", "Wardrobe Divider");
            yield return Rearrange(0, "room20_4_dawn_behind_the_beds", ("Wardrobe", new Vector3(6.0f, 0f, -2.9f)));
            yield return Step("down -> the screen, walked over at dawn", "Wardrobe Divider", "Screen");
            yield return Step("screen -> the wardrobe's dawn shadow", "Screen", "Wardrobe");
            yield return Climb("wardrobe -> the rope", "Wardrobe", "PullRope");
            yield return OffRope("rope -> plank", "Plank");
            yield return Step("plank -> home", "Plank", "DOORSTEP", true);
            yield return Won("room20");
        }

        // ---------- shared steps ----------

        void Log(string line)
        {
            Debug.Log("[AUTODEMO] " + line);
            File.AppendAllText(reportPath, line + Environment.NewLine);
        }

        void Check(bool ok, string what)
        {
            if (!ok) failures++;
            Log((ok ? "PASS  " : "FAIL  ") + what);
        }

        IEnumerator Shot(string name)
        {
            // Windowless runs: render the cameras off-screen if there is a graphics device, else logic only.
            if (Application.isBatchMode)
            {
                if (Snapshot.CanRenderOffscreen) Snapshot.RenderCamerasToPng(Path.Combine(shotDir, name + ".png"));
                yield return null;
                yield break;
            }
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(shotDir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;
        }

        IEnumerator ToWall()
        {
            shadowWall.Recompute();
            game.ToggleMode();
            yield return new WaitForSeconds(1.0f);
            Check(game.Mode == GameMode.Wall, "Shift: into the shadow");
        }

        IEnumerator ToRoom()
        {
            game.ToggleMode();
            yield return new WaitForSeconds(1.0f);
            Check(game.Mode == GameMode.Room, "Shift: back to the room");
        }

        IEnumerator NextRoomOrQuit(string room)
        {
            // The kid hops into the corner and the page turns; Enter is taken only once the page has settled.
            float waited = 0f;
            while (!game.ExitReady && waited < 6f) { waited += Time.deltaTime; yield return null; }
            Check(game.ExitReady, $"the page turns and settles after the win ({waited:F1} s)");
            Log(failures == 0 ? $"RESULT {room} all checks passed" : $"RESULT {room} {failures} check(s) failed");
            int stopAfter = -1;
            var cli = Environment.GetCommandLineArgs();
            for (int i = 0; i < cli.Length - 1; i++) if (cli[i] == "-to") int.TryParse(cli[i + 1], out stopAfter);
            int here = int.TryParse(room.Replace("room", ""), out int rn) ? rn : 0;
            if (string.IsNullOrEmpty(game.nextScene) || (stopAfter > 0 && here >= stopAfter))
            {
                yield return Shot(room + "_home");
                GameInput.ResetBot();
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            // Enter goes on to the next room; that room's AutoDemo takes over from there.
            GameInput.BotActive = true;
            GameInput.BotQueueConfirm();
            yield return new WaitForSeconds(3f);
            Log("FAIL  Enter did not load the next room");
            Application.Quit();
        }

        /// <summary>Jump from where the shadow stands and press F the moment it touches the handle's shadow.</summary>
        /// <summary>
        /// Ropes are pulled in the room with the mouse now (the kid no longer pulls them; their shadows are
        /// ladders). Back to the room if needed, take the rope's handle with the bot mouse, draw it down.
        /// </summary>
        IEnumerator JumpAndPull(PullRope rope, string shotName)
        {
            if (game.Mode == GameMode.Wall) yield return ToRoom();
            yield return MousePull(rope, shotName);
            Check(rope.Pulled, "the mouse pulls the rope down");
            float t = 0f;
            while (t < 6f && rope.mechanism != null && !rope.mechanism.Finished) { t += Time.deltaTime; yield return null; }
            Check(game.Mode == GameMode.Room, "the rope's mechanism has moved the room");
        }

        IEnumerator MousePull(PullRope rope, string shotName)
        {
            Camera cam = game.cam;
            GameInput.BotMouseActive = true;
            Vector3 grip = rope.ropeRoot.position + Vector3.up * .3f;
            GameInput.BotMousePosition = cam.WorldToScreenPoint(grip);
            for (int i = 0; i < 10 && editor.HoveredRope != rope; i++) yield return null;
            string hit = Physics.Raycast(cam.ScreenPointToRay(GameInput.BotMousePosition), out var info, 200f) ? info.collider.name + " in " + info.collider.transform.parent?.name : "nothing";
            Check(editor.HoveredRope == rope, "the pointer finds the rope's handle" + (editor.HoveredRope == rope ? "" : " (it hits " + hit + ")"));
            GameInput.BotMousePress();
            yield return null;
            yield return null;
            Vector2 from = GameInput.BotMousePosition;
            for (int i = 1; i <= 16 && !rope.Pulled; i++)
            {
                GameInput.BotMousePosition = from + Vector2.down * (9f * i);
                if (i == 8 && shotName != null) yield return Shot(shotName);
                else yield return null;
            }
            GameInput.BotMouseHeld = false;
            yield return null;
            GameInput.BotMousePosition = new Vector2(5f, 5f);
            GameInput.BotMouseActive = false;
        }

        /// <summary>Drag the crate with the (bot) mouse through the real RoomEditor code path.</summary>
        IEnumerator DragTest()
        {
            var crate = roomRoot.Find("Crate").GetComponent<Furniture>();
            var bed = roomRoot.Find("Bed").GetComponent<Furniture>();
            Camera cam = game.cam;
            GameInput.BotMouseActive = true;

            // 1) Plain drag two metres to the right (short of the table, which can hide it from the camera).
            Vector3 start = crate.transform.position;
            var shift = new Vector3(2f, 0f, 0f);
            yield return Drag(cam, crate, start + shift);
            Vector3 moved = crate.transform.position;
            Check(Vector3.Distance(moved, start + shift) < 0.13f,
                $"mouse drag moves the crate ({start} -> {moved})");

            // 2) Drag it into the bed: it must stop at the bed instead of overlapping it.
            yield return Drag(cam, crate, bed.transform.position);
            Vector3 blocked = crate.transform.position;
            bool overlaps = crate.FootprintAt(blocked).Overlaps(bed.FootprintAt(bed.transform.position));
            Check(!overlaps && blocked.x > moved.x + 1f, $"crate slides up to the bed but not into it (stopped at {blocked})");

            GameInput.BotMousePosition = new Vector2(5f, 5f); // park the bot cursor
        }

        IEnumerator Drag(Camera cam, Furniture f, Vector3 targetFloor)
        {
            // take it by its cloth handle (the only part the mouse can hold), or under the top face if it has none
            var handle = RoomEditor.HandleOf(f);
            Vector3 grab = handle != null ? handle.GrabPoint : f.transform.position + new Vector3(0f, 0.95f, 0f);
            GameInput.BotMousePosition = cam.WorldToScreenPoint(grab);
            yield return new WaitForFixedUpdate(); // colliders synced after earlier moves
            yield return null;
            yield return null; // the cursor reads the editor's hover, which may update after it within a frame
            Check(GameCursor.Current == GameCursor.Look.Hover, "cursor shows 'hover' over the " + f.displayName + " (" + GameCursor.Current + ")");
            GameInput.BotMousePress();
            yield return null;
            yield return null;
            Check(editor.Dragging == f, "mouse grabs the " + f.displayName);
            yield return null;
            Check(GameCursor.Current == GameCursor.Look.Grab, "cursor shows 'grab' while dragging the " + f.displayName + " (" + GameCursor.Current + ")");

            // Floor point currently under the cursor, then sweep it by the wanted offset.
            Ray ray = cam.ScreenPointToRay(GameInput.BotMousePosition);
            new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float d);
            Vector3 floorUnder = ray.GetPoint(d);
            Vector3 delta = targetFloor - f.transform.position;
            delta.y = 0f;
            const int steps = 20;
            for (int i = 1; i <= steps; i++)
            {
                GameInput.BotMousePosition = cam.WorldToScreenPoint(floorUnder + delta * (i / (float)steps));
                yield return null;
            }
            GameInput.BotMouseHeld = false;
            yield return null;
            // furniture glides to its snapped spot after release
            float wait = 0f;
            while (f.IsMoving && wait < 1f) { wait += Time.deltaTime; yield return null; }
        }

        void Place(string name, Vector3 pos)
        {
            var f = roomRoot.Find(name).GetComponent<Furniture>();
            bool ok = editor.IsFree(f, pos);
            if (ok) f.PlaceAt(pos);
            Check(ok, "place " + f.displayName + " at " + pos);
        }

        /// <summary>Top surface of a shadow: highest y and the x range along that top edge.</summary>
        bool TopOf(string furniture, string part, out float topY, out float leftX, out float rightX)
        {
            topY = leftX = rightX = 0f;
            if (furniture == "DOORSTEP") return Top("DOORSTEP", out topY, out leftX, out rightX);
            shadowWall.Recompute();
            var e = shadowWall.Find(furniture, part);
            if (e == null || e.points.Length == 0) return false;
            topY = float.MinValue;
            foreach (var p in e.points) topY = Mathf.Max(topY, p.y);
            leftX = float.MaxValue; rightX = float.MinValue;
            foreach (var p in e.points)
                if (p.y > topY - 0.02f) { leftX = Mathf.Min(leftX, p.x); rightX = Mathf.Max(rightX, p.x); }
            return true;
        }

        /// <summary>
        /// Stand on a shadow's top (or the floor), then jump toward the next one in direction dir.
        /// runUp: start further back and take off at the edge at full speed.
        /// shouldSucceed = false checks that a jump is NOT possible.
        /// </summary>
        IEnumerator JumpTest(string label, string from, string toFurniture, string toPart, bool expectWin,
            int dir = 1, bool runUp = false, bool shouldSucceed = true, bool straightUp = false, float floorX = float.NaN)
        {
            float half = player.Size.y * 0.5f;
            Vector2 start;
            float edge = 0f;
            if (from == null && !float.IsNaN(floorX))
            {
                start = new Vector2(floorX, half + 0.02f);
            }
            else if (from == null)
            {
                TopOf(toFurniture, toPart, out _, out float lx, out float rx);
                start = new Vector2(dir > 0 ? lx - 1.0f : rx + 1.0f, half + 0.02f);
            }
            else
            {
                string[] parts = from.Split('/');
                if (!TopOf(parts[0], parts[1], out float y0, out float lx, out float rx))
                {
                    Check(false, label + ": source shadow missing");
                    yield break;
                }
                edge = dir > 0 ? rx : lx;
                float back = runUp ? Mathf.Min(1.2f, rx - lx - 0.3f) : 0.35f;
                start = new Vector2(edge - dir * back, y0 + half + 0.05f);
            }

            GameInput.BotMove = 0f;
            GameInput.BotJumpHeld = false;
            player.Teleport(start);
            yield return new WaitForSeconds(0.4f);

            if (runUp && from != null)
            {
                GameInput.BotMove = dir;
                float t = 0f;
                while (t < 1.5f && (dir > 0 ? player.transform.position.x < edge - 0.12f : player.transform.position.x > edge + 0.12f))
                {
                    t += Time.deltaTime;
                    yield return null;
                }
            }

            GameInput.BotMove = straightUp ? 0f : dir;
            GameInput.BotJumpHeld = true;
            GameInput.BotQueueJump();
            yield return WatchJump(toFurniture, toPart, expectWin, dir);
            Check(lastJumpOk == shouldSucceed, label + (shouldSucceed ? "" : $" (it {(lastJumpOk ? "worked" : "did not work")})"));
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>Run from wherever the shadow stands and jump at jumpX, expecting to reach the window.</summary>
        IEnumerator RunFromHere(string label, float jumpX, int dir)
        {
            GameInput.BotMove = dir;
            float t = 0f;
            while (t < 2f && (dir > 0 ? player.transform.position.x < jumpX : player.transform.position.x > jumpX))
            {
                t += Time.deltaTime;
                yield return null;
            }
            Log($"{label}: take off at {player.transform.position.x:F2},{player.WorldBounds.min.y:F2}");
            GameInput.BotJumpHeld = true;
            GameInput.BotQueueJump();
            yield return WatchJump(null, null, true, dir);
        }

        IEnumerator WatchJump(string toFurniture, string toPart, bool expectWin, int dir)
        {
            float targetTop = 0f, targetL = 0f, targetR = 0f;
            if (toFurniture != null) TopOf(toFurniture, toPart, out targetTop, out targetL, out targetR);

            lastJumpOk = false;
            float elapsed = 0f;
            float highest = float.MinValue, startX = player.transform.position.x, startFeet = player.WorldBounds.min.y;
            while (elapsed < 1.6f)
            {
                elapsed += Time.deltaTime;
                float feet = player.WorldBounds.min.y;
                float x = player.transform.position.x;
                highest = Mathf.Max(highest, feet);
                // Like a player would: once above the target's top, let go of the direction key so we land on it.
                if (toFurniture != null && feet > targetTop &&
                    (dir > 0 ? x > targetL + 0.45f : x < targetR - 0.45f))
                    GameInput.BotMove = 0f;
                if (expectWin && game.Mode == GameMode.Won) { lastJumpOk = true; break; }
                if (!expectWin && elapsed > 0.15f && player.Grounded && Mathf.Abs(feet - targetTop) < 0.12f)
                {
                    lastJumpOk = true;
                    break;
                }
                yield return null;
            }
            // every jump of the route, for the level-design review: where it starts, how high it gets, and whether
            // the head met the ceiling (y = 10: feet can rise to 9.1 at most)
            Log($"      JUMPLOG from ({startX:F2}, {startFeet:F2}) to {(toFurniture ?? (expectWin ? "the fold" : "?"))}: peak feet {highest:F2}" +
                (highest > 9.0f ? "  CEILING" : "") + $", {(lastJumpOk ? "made it" : "missed")}");
            if (!lastJumpOk && toFurniture != null)
                Log($"      jump from x {startX:F2}: feet peaked at {highest:F2}, ended at {player.WorldBounds.min.y:F2}, x {player.transform.position.x:F2}; " +
                    $"target top {targetTop:F2} over x {targetL:F2}..{targetR:F2}");
            GameInput.BotMove = 0f;
            GameInput.BotJumpHeld = false;
        }
    }
}
