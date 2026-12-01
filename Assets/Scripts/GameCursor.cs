using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorrowedShadow
{
    /// <summary>
    /// The mouse cursor: a little shadow with flapping hands (the artist's drawings in Resources/Cursor,
    /// made by Tools/make_cursor.py). Three looks, four frames each:
    ///   Idle  - nothing under the pointer,
    ///   Hover - something you can use: furniture that can be dragged, a menu button, a time on the dial,
    ///   Grab  - dragging furniture, or holding the mouse down on a button.
    /// The game draws it itself (the system cursor is hidden) so it can animate. It is hidden while you play the
    /// shadow on the wall: the mouse does nothing there, and a black round head would look like a second kid.
    /// The hotspot is the centre of the head, which sits at the same spot in every frame.
    /// IMGUI code reports clickable areas with <see cref="Button"/> or <see cref="MarkHover"/>.
    /// Starts itself; nothing in the scenes refers to it.
    /// </summary>
    public class GameCursor : MonoBehaviour
    {
        public enum Look { Idle, Hover, Grab }

        const float FramesPerSecond = 8f;
        const float HeightAt1080 = 70f;     // the texture has a margin; the figure itself is about 60 px wide on a 1080p screen
        const float PressTime = 0.16f;      // the squash when the button goes down

        static GameCursor instance;
        static int uiHoverFrame = -10;

        Texture2D[][] frames;               // [look][frame]
        RoomEditor editor;
        GameController game;
        bool wasHeld;
        float pressedAt = -10f;

        /// <summary>What the cursor shows this frame (for tests).</summary>
        public static Look Current { get; private set; }

        /// <summary>True while the cursor is drawn this frame (for tests).</summary>
        public static bool Shown { get; private set; }

        /// <summary>How far the cursor reaches to the right of the pointer, so labels can sit clear of it.</summary>
        public static float Reach => instance != null && instance.enabled ? DrawSize * 0.5f : 12f;

        static float DrawSize => HeightAt1080 * Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("GameCursor");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameCursor>();
        }

        /// <summary>An invisible IMGUI button that also tells the cursor it is over something clickable.</summary>
        public static bool Button(Rect r)
        {
            MarkHover(r);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Call from OnGUI with a rectangle in the current GUI space (matrix and groups are handled).</summary>
        public static void MarkHover(Rect r)
        {
            Vector2 p = GameInput.MousePosition;
            p.y = Screen.height - p.y;
            if (r.Contains(GUIUtility.ScreenToGUIPoint(p))) uiHoverFrame = Time.frameCount;
        }

        void Awake()
        {
            string[] names = { "idle", "hover", "grab" };
            frames = new Texture2D[names.Length][];
            for (int s = 0; s < names.Length; s++)
            {
                frames[s] = new Texture2D[4];
                for (int k = 0; k < 4; k++)
                {
                    frames[s][k] = Resources.Load<Texture2D>("Cursor/" + names[s] + "_" + (k + 1));
                    if (frames[s][k] == null)
                    {
                        Debug.LogWarning("[CURSOR] missing Resources/Cursor/" + names[s] + "_" + (k + 1) + "; keeping the system cursor");
                        enabled = false;
                        return;
                    }
                }
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            FindSceneParts();
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Cursor.visible = true;
        }

        void OnDisable() => Cursor.visible = true;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => FindSceneParts();

        void FindSceneParts()
        {
            editor = FindAnyObjectByType<RoomEditor>();
            game = FindAnyObjectByType<GameController>();
        }

        void Update()
        {
            bool held = GameInput.MouseHeld;
            if (held && !wasHeld) pressedAt = Time.unscaledTime;
            wasHeld = held;

            Current = PickLook(held);
            Shown = PointerAvailable() && !OnTheWall();
            // The game draws its own cursor; the system one stays hidden while the game window has focus.
            Cursor.visible = false;
        }

        Look PickLook(bool held)
        {
            if (editor != null && (editor.Dragging != null || editor.PullingRope != null)) return Look.Grab;
            bool overUi = Time.frameCount - uiHoverFrame <= 1;
            if (overUi) return held ? Look.Grab : Look.Hover;
            if (editor != null && editor.editingEnabled && editor.HoveredRope != null) return Look.Hover;
            if (editor != null && editor.editingEnabled && editor.Hovered != null && editor.Hovered.movable) return Look.Hover;
            return Look.Idle;
        }

        bool OnTheWall()
        {
            if (game == null) return false;
            var m = game.Mode;
            return m == GameMode.ToWall || m == GameMode.Wall || m == GameMode.Won;
        }

        static bool PointerAvailable()
        {
            if (GameInput.BotMouseActive) return true;
            if (Application.isBatchMode || !Application.isFocused) return false;
            Vector2 p = GameInput.MousePosition;
            return p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height;
        }

        void OnGUI()
        {
            GUI.depth = -1000; // drawn after (on top of) every other OnGUI
            if (Event.current.type != EventType.Repaint || !Shown) return;

            var tex = frames[(int)Current][(int)(Time.unscaledTime * FramesPerSecond) % 4];
            float size = DrawSize;
            float w = size, h = size;
            float t = (Time.unscaledTime - pressedAt) / PressTime;
            if (t >= 0f && t < 1f)
            {
                float squash = 0.14f * (1f - t);
                w *= 1f + squash * 0.6f;
                h *= 1f - squash;
            }

            Vector2 p = GameInput.MousePosition;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUI.DrawTexture(new Rect(p.x - w * 0.5f, Screen.height - p.y - h * 0.5f, w, h), tex);
            GUI.matrix = old;
        }
    }
}
