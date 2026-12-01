using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BorrowedShadow
{
    public enum GameMode { Room, ToWall, Wall, ToRoom, Cutscene, Won }

    /// <summary>
    /// Switches between arranging the room (3D) and walking as the shadow (wall),
    /// lets the shadow pull ropes, checks the goal and moves on to the next room.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        public Camera cam;
        public SunController sun;
        public RoomEditor editor;
        public ShadowWall shadowWall;
        public ShadowPlayer player;
        public Transform roomRoot;

        [Header("Room")]
        public string roomTitle = "Room 1 · Shadow Steps";
        public string goalText = "Goal: reach the lifted corner of the shadow";
        [Tooltip("Scene loaded with Enter after slipping through the fold. Empty = last room.")]
        public string nextScene = "";
        public string menuScene = "Menu";

        [Header("Goal: the shadow fold, in wall coordinates")]
        public Rect windowRect = new Rect(5.4f, 5.0f, 1.2f, 1.2f);
        public Renderer windowGlass;
        // Preserve the serialized layout of the shipped Mono player and existing rooms.
        [HideInInspector] public Color windowIdle, windowWon;
        [HideInInspector] public float windowBreathe;

        [Header("Camera")]
        // the shadow stage is 16 x 10 (raised from 9 on 2026-12-02 so jumps up high keep their arc)
        public Vector3 roomCamPos = new Vector3(0f, 9f, -16.5f);
        public Vector3 roomCamTarget = new Vector3(0f, 4f, -3f);
        public float roomFov = 55f;
        public Vector3 wallCamPos = new Vector3(0f, 5f, -12.9f);
        public float wallFov = 45f;
        public float transitionTime = 0.6f;

        [Header("Wall preview (picture-in-picture while arranging the room)")]
        public Camera previewCamera;
        public bool previewOn = true;

        [Header("Feel")]
        public float winFlyTime = 0.9f;

        GameMode mode = GameMode.Room;
        float wonAt;
        float blend; // 0 = room view, 1 = wall view
        bool ghosted;
        Renderer[] roomRenderers;
        ShadowCastingMode[] roomShadowModes;
        PullRope[] ropes;
        PullRope nearRope;

        GoalBeacon goal;
        GoalDoor door;
        PageTurn pageTurn;
        PaperHud hud;

        public GameMode Mode => mode;
        public float ExitProgress => mode == GameMode.Won ? Mathf.Clamp01((Time.time - wonAt) / Mathf.Max(0.01f, winFlyTime)) : 0f;
        public PullRope NearRope => nearRope;
        /// <summary>After a win: the page has turned and settled, Enter now goes on.</summary>
        public bool ExitReady => mode == GameMode.Won && pageTurn != null && pageTurn.Ready;

        void Start()
        {
            if (goalText == "Goal: help the shadow reach the glowing window") goalText = "Goal: reach the lifted corner of the shadow";
            if (goalText == "Goal: the window is too high... but a rope hangs in the room") goalText = "Goal: the fold is too high... but a rope hangs in the room";
            roomRenderers = roomRoot.GetComponentsInChildren<Renderer>(true);
            roomShadowModes = new ShadowCastingMode[roomRenderers.Length];
            for (int i = 0; i < roomRenderers.Length; i++) roomShadowModes[i] = roomRenderers[i].shadowCastingMode;
            ropes = roomRoot.GetComponentsInChildren<PullRope>();
            goal = FindAnyObjectByType<GoalBeacon>();
            door = FindAnyObjectByType<GoalDoor>();
            hud = gameObject.AddComponent<PaperHud>();
            hud.game = this; hud.sun = sun; hud.player = player; hud.cam = cam; hud.preview = previewCamera; hud.editor = editor;
            hud.number = RoomIndex(SceneManager.GetActiveScene().name);
            int dot = roomTitle.IndexOf('·');
            hud.roomName = (dot >= 0 ? roomTitle.Substring(dot + 1) : roomTitle).Trim();
            string goalLine = goalText.StartsWith("Goal:") ? goalText.Substring(5).Trim() : goalText.Trim();
            if (goalLine.Length > 0) goalLine = char.ToUpper(goalLine[0]) + goalLine.Substring(1) + (goalLine.EndsWith(".") ? "" : ".");
            hud.line = goalLine;
            ApplyCamera(0f);
            EnterRoom();
        }

        void Update()
        {
            if (GameInput.QuitPressed)
            {
                if (mode == GameMode.Won) SceneManager.LoadScene(menuScene);
                else hud.TogglePause();      // Esc: the pause card with every key (Resume / Rooms / Title)
                return;
            }
            if (hud != null && hud.Paused) return;
            if (GameInput.RestartPressed)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            if (GameInput.PreviewTogglePressed) previewOn = !previewOn;
            if (previewCamera != null) previewCamera.enabled = previewOn && mode == GameMode.Room;

            switch (mode)
            {
                case GameMode.Room:
                    if (GameInput.ToggleModePressed) ToggleMode();
                    break;

                case GameMode.ToWall:
                    blend = Mathf.MoveTowards(blend, 1f, Time.deltaTime / transitionTime);
                    ApplyCamera(blend);
                    if (blend >= 0.5f) SetGhost(true);
                    if (blend >= 1f) EnterWall();
                    break;

                case GameMode.Wall:
                    if (GameInput.ToggleModePressed) { nearRope = null; ToggleMode(); break; }
                    // Ropes are pulled in the room with the mouse now; on the wall their shadows are ladders.
                    GameInput.ConsumeInteractPressed();
                    RefreshLadders();
                    if (door != null ? door.KidOnDoorstep(player) : PlayerInWindow()) Win();
                    break;

                case GameMode.ToRoom:
                    blend = Mathf.MoveTowards(blend, 0f, Time.deltaTime / transitionTime);
                    ApplyCamera(blend);
                    if (blend <= 0.5f) SetGhost(false);
                    if (blend <= 0f) EnterRoom();
                    break;

                case GameMode.Won:
                    // Presses before the page has settled are dropped, so they do not carry into the next room.
                    if (!AutoDemo.Active && ExitReady)
                    {
                        // back to the scroll: the roll lets go of the next stretch and the kid walks to the next room
                        MainMenu.ArrivedFrom = RoomIndex(SceneManager.GetActiveScene().name) - 1;
                        SceneManager.LoadScene(menuScene);
                    }
                    else if (GameInput.ConsumeConfirmPressed() && ExitReady)
                        SceneManager.LoadScene(string.IsNullOrEmpty(nextScene) ? menuScene : nextScene);
                    break;
            }
        }

        public void ToggleMode()
        {
            if (mode == GameMode.Room)
            {
                editor.editingEnabled = false;
                editor.SettleAll();      // furniture still gliding lands where it was going
                sun.inputEnabled = false;
                sun.SnapToTarget();      // the wall must not change under the shadow's feet
                shadowWall.Recompute();
                mode = GameMode.ToWall;
            }
            else if (mode == GameMode.Wall)
            {
                player.SetControl(false);
                mode = GameMode.ToRoom;
            }
        }

        void EnterRoom()
        {
            mode = GameMode.Room;
            blend = 0f;
            ApplyCamera(0f);
            SetGhost(false);
            editor.editingEnabled = true;
            sun.inputEnabled = true;
        }

        void EnterWall()
        {
            mode = GameMode.Wall;
            blend = 1f;
            RefreshLadders();
            player.ResolveOverlap();
            player.SetControl(true);
        }

        void Win()
        {
            mode = GameMode.Won;
            wonAt = Time.time;
            player.SetControl(false);
            if (!AutoDemo.Active) MainMenu.MarkCleared(SceneManager.GetActiveScene().name);
            Debug.Log("[GAME] Shadow slipped through the fold.");
            StartCoroutine(door != null ? IntoTheDoor() : IntoTheFold());
        }

        /// <summary>
        /// The exit since 2026-12-02 (ArtReview/Goal/goal_cut_sheet.png): standing on the doorstep, the wallpaper door
        /// peels open along its cut onto the dark; the kid walks to the middle of the doorway and fades into it;
        /// then the whole room turns over like a page.
        /// </summary>
        IEnumerator IntoTheDoor()
        {
            Transform p = player.transform;
            var kid = p.GetComponentInChildren<ShadowKidAnimator>();
            door.BeginOpen();
            yield return new WaitForSeconds(.32f);

            // a few steps into the doorway
            float x0 = p.position.x, x1 = door.Centre.x;
            if (Mathf.Abs(x1 - x0) > .05f)
            {
                player.Face(x1 > x0 ? 1 : -1);
                float time = Mathf.Clamp(Mathf.Abs(x1 - x0) / 2.4f, .15f, .6f), start = Time.time;
                if (kid != null) kid.ScriptedWalk = 2.4f;
                while (Time.time - start < time)
                {
                    float s = Mathf.SmoothStep(0f, 1f, (Time.time - start) / time);
                    p.position = new Vector3(Mathf.Lerp(x0, x1, s), p.position.y, p.position.z);
                    yield return null;
                }
                if (kid != null) kid.ScriptedWalk = 0f;
            }

            // into the dark: smaller and fainter, eyes last
            var sprites = p.GetComponentsInChildren<SpriteRenderer>();
            var colors = new Color[sprites.Length];
            for (int i = 0; i < sprites.Length; i++) colors[i] = sprites[i].color;
            Vector3 scale0 = player.visual != null ? player.visual.localScale : Vector3.one;
            float fadeStart = Time.time;
            const float fade = .5f;
            while (Time.time - fadeStart < fade)
            {
                float s = (Time.time - fadeStart) / fade;
                for (int i = 0; i < sprites.Length; i++)
                {
                    bool eye = kid != null && (sprites[i] == kid.nearEye || sprites[i] == kid.farEye);
                    float a = eye ? 1f - Mathf.Clamp01((s - .35f) / .65f) : 1f - Mathf.Clamp01(s / .7f);
                    sprites[i].color = new Color(colors[i].r, colors[i].g, colors[i].b, colors[i].a * a);
                }
                if (player.visual != null) player.visual.localScale = scale0 * Mathf.Lerp(1f, .82f, s);
                yield return null;
            }
            foreach (var r in p.GetComponentsInChildren<Renderer>()) r.enabled = false;

            Vector3 goalScreen = cam.WorldToScreenPoint(door.WorldCentre);
            pageTurn = gameObject.AddComponent<PageTurn>();
            pageTurn.toDesk = !AutoDemo.Active;
            pageTurn.Begin(goalScreen, false, NextNumber(), NextName());
        }

        /// <summary>
        /// The exit (ArtSource/Goal/goal_plan.md): the corner peels open and home shows (0 - 0.38 s); the kid,
        /// at its own size and warmed on the side facing the light, hops in and drops behind the opening's lower
        /// lip (it is cut off below the lip line); once it is gone the whole room turns over like a page.
        /// </summary>
        IEnumerator IntoTheFold()
        {
            Transform p = player.transform;
            var kid = p.GetComponentInChildren<ShadowKidAnimator>();
            if (goal == null) goal = FindAnyObjectByType<GoalBeacon>();
            if (goal != null) goal.BeginExit();
            float t0 = Time.time;

            // The cut-off: a sprite material that hides what lies below the lip. The eyes keep their colour.
            var shader = Resources.Load<Shader>("KidClip");
            var sprites = p.GetComponentsInChildren<SpriteRenderer>();
            Material bodyClip = shader != null ? new Material(shader) : null;
            Material eyeClip = shader != null ? new Material(shader) : null;
            if (eyeClip != null) eyeClip.SetFloat("_WarmMask", 0f);
            foreach (var s in sprites)
            {
                bool eye = kid != null && (s == kid.nearEye || s == kid.farEye);
                if (bodyClip != null) s.sharedMaterial = eye ? eyeClip : bodyClip;
            }
            void SetClip(string name, Vector4 value) { if (bodyClip) { bodyClip.SetVector(name, value); eyeClip.SetVector(name, value); } }
            void SetClipFloat(string name, float value) { if (bodyClip) { bodyClip.SetFloat(name, value); eyeClip.SetFloat(name, value); } }

            Bounds b = player.WorldBounds;
            float height = b.size.y;
            float feetOffset = p.position.y - b.min.y;
            float z = p.position.z;
            Vector2 lipA = windowRect.min, lipB = new Vector2(windowRect.xMax, windowRect.yMin);
            float LipY(float x) => Mathf.Lerp(lipA.y, lipB.y, Mathf.InverseLerp(lipA.x, lipB.x, x));
            SetClipFloat("_WarmFrom", windowRect.center.x);

            // 1. The corner opens; the kid stands in the warm light.
            while (Time.time - t0 < GoalBeacon.HoldUntil)
            {
                float k = Mathf.Clamp01((Time.time - t0) / GoalBeacon.RevealTime);
                if (bodyClip) bodyClip.SetColor("_Warm", new Color(1f, .75f, .42f, .2f * k));
                yield return null;
            }

            // 2. A small hop in, about a third of its height, landing behind the lip.
            if (goal != null && goal.Lip(out var a, out var c)) { lipA = a; lipB = c; }
            Vector2 n = new Vector2(-(lipB.y - lipA.y), lipB.x - lipA.x).normalized;
            if (n.y < 0f) n = -n;
            SetClip("_ClipLine", new Vector4(lipA.x, lipA.y, n.x, n.y));
            SetClip("_ClipSpan", new Vector4(Mathf.Min(lipA.x, lipB.x), Mathf.Max(lipA.x, lipB.x), 0f, 0f));
            Vector2 inside = goal != null ? goal.Inside : windowRect.center;
            Vector2 feet0 = new Vector2(p.position.x, p.position.y - feetOffset);
            Vector2 feet1 = new Vector2(inside.x, LipY(inside.x) - .12f * height);
            float apex = Mathf.Max(feet0.y, LipY(inside.x)) + .22f * height;
            const float hopTime = .42f;
            float hopStart = Time.time;
            float lastY = feet0.y, vy = 0f;
            bool clipping = false;
            while (Time.time - hopStart < hopTime)
            {
                float s = Mathf.Clamp01((Time.time - hopStart) / hopTime);
                float x = Mathf.Lerp(feet0.x, feet1.x, Mathf.SmoothStep(0f, 1f, s));
                // a parabola through feet0 (s = 0), the apex (halfway) and feet1 (s = 1)
                float y =(1 - s) * (1 - s) * feet0.y + 2 * (1 - s) * s * (2f * apex - .5f * (feet0.y + feet1.y)) + s * s * feet1.y;
                vy = (y - lastY) / Mathf.Max(Time.deltaTime, 1e-4f);
                lastY = y;
                if (kid != null) kid.ScriptedAir = vy > 0f ? 1 : -1;
                if (!clipping && y > LipY(x) + .02f) { clipping = true; SetClipFloat("_ClipOn", 1f); }
                p.position = new Vector3(x, y + feetOffset, z);
                yield return null;
            }

            // 3. Keep dropping until the head has gone behind the lip too.
            if (!clipping) SetClipFloat("_ClipOn", 1f);
            float feetY = lastY;
            vy = Mathf.Min(vy, -2f);
            while (feetY + height > LipY(feet1.x) - .02f && Time.time - t0 < 3f)
            {
                vy -= 30f * Time.deltaTime;
                feetY += vy * Time.deltaTime;
                p.position = new Vector3(feet1.x, feetY + feetOffset, z);
                yield return null;
            }
            foreach (var r in p.GetComponentsInChildren<Renderer>()) r.enabled = false;
            if (kid != null) kid.ScriptedAir = 0;

            // 4. The page turns.
            if (goal != null) goal.PageTurning();
            Vector3 goalScreen = cam.WorldToScreenPoint(goal != null ? goal.WorldCentre : (Vector3)windowRect.center);
            pageTurn = gameObject.AddComponent<PageTurn>();
            // Players fall back onto the desk and the scroll (no ending page); the auto-demo plays on room by room.
            pageTurn.toDesk = !AutoDemo.Active;
            pageTurn.Begin(goalScreen, false, NextNumber(), NextName());
        }

        string NextNumber()
        {
            int n = RoomIndex(nextScene);
            return n > 0 ? $"ROOM   {n:00}   /   {UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings - 1}" : "";
        }

        string NextName()
        {
            int n = RoomIndex(nextScene);
            var names = MainMenu.KnownRoomNames;
            if (n > 0 && names != null && n <= names.Length) return names[n - 1];
            return n > 0 ? $"Room {n}" : nextScene;
        }

        static int RoomIndex(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return 0;
            var digits = new System.Text.StringBuilder();
            foreach (char ch in scene) if (char.IsDigit(ch)) digits.Append(ch);
            return int.TryParse(digits.ToString(), out int n) ? n : 0;
        }

        public bool PlayerInWindow()
        {
            return PlayerRect().Overlaps(windowRect);
        }

        Rect PlayerRect()
        {
            Bounds b = player.WorldBounds;
            return new Rect(b.min.x, b.min.y, b.size.x, b.size.y);
        }

        // ---------- ropes ----------

        /// <summary>Every rope's shadow on the wall, for the kid to climb.</summary>
        void RefreshLadders()
        {
            player.Ladders.Clear();
            if (ropes == null) return;
            foreach (var rope in ropes)
                if (rope.LadderRect(shadowWall, out Rect r) && r.height > .3f) player.Ladders.Add(r);
        }

        PullRope FindReachableRope()
        {
            Rect me = PlayerRect();
            foreach (var rope in ropes)
            {
                if (rope.Pulled) continue;
                if (!shadowWall.TryGetBounds(rope.handleCaster, out Rect handle)) continue;
                handle.xMin -= 0.15f; handle.xMax += 0.15f;
                handle.yMin -= 0.15f; handle.yMax += 0.15f;
                if (me.Overlaps(handle)) return rope;
            }
            return null;
        }

        /// <summary>
        /// The shadow pulls the rope; the camera flies back into the room so you watch the real
        /// room change, and you stay in the room to rearrange around the new state.
        /// </summary>
        IEnumerator PullSequence(PullRope rope)
        {
            mode = GameMode.Cutscene;
            nearRope = null;
            player.SetControl(false);
            Debug.Log("[GAME] Shadow pulled " + rope.name);

            yield return rope.PullRoutine();
            yield return new WaitForSeconds(0.25f);

            if (rope.mechanism != null) rope.mechanism.Trigger();
            while (blend > 0f)
            {
                blend = Mathf.MoveTowards(blend, 0f, Time.deltaTime / transitionTime);
                ApplyCamera(blend);
                if (blend <= 0.5f) SetGhost(false);
                yield return null;
            }
            if (rope.mechanism != null)
                while (!rope.mechanism.Finished) yield return null;
            yield return new WaitForSeconds(0.2f);
            EnterRoom();
        }

        // ---------- view ----------

        /// <summary>In shadow mode the room's contents vanish from view but keep casting floor shadows.</summary>
        void SetGhost(bool on)
        {
            if (ghosted == on) return;
            ghosted = on;
            for (int i = 0; i < roomRenderers.Length; i++)
            {
                var r = roomRenderers[i];
                if (roomShadowModes[i] == ShadowCastingMode.Off)
                    r.forceRenderingOff = on; // things that never cast shadows (curtain) just disappear
                else
                    r.shadowCastingMode = on ? ShadowCastingMode.ShadowsOnly : roomShadowModes[i];
            }
        }

        void ApplyCamera(float k)
        {
            float s = k * k * (3f - 2f * k);
            Quaternion roomRot = Quaternion.LookRotation(roomCamTarget - roomCamPos, Vector3.up);
            cam.transform.SetPositionAndRotation(
                Vector3.Lerp(roomCamPos, wallCamPos, s),
                Quaternion.Slerp(roomRot, Quaternion.identity, s));
            cam.fieldOfView = Mathf.Lerp(roomFov, wallFov, s);
        }

        // The room's UI is drawn by PaperHud; after a win, PageTurn draws the next page and its Enter prompt.
    }
}
