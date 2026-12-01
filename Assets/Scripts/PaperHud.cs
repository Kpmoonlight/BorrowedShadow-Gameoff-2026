using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorrowedShadow
{
    /// <summary>
    /// The in-room UI, all paper pinned in the bedroom (ArtReview/HUD): a note with the room's name that drops in
    /// and then folds into the top-left corner (hover to read it again); keycaps that show up beside the thing they
    /// work on the first time you need them and never again; the Esc pause card with every key; the time of day as
    /// a paper sun on a pinned paper arch; the wall preview as a polaroid clipped to a string of fairy lights.
    /// Laid out on a page 900 units tall (scaled to the screen); art from Resources/Hud (Tools/make_hud_art.py).
    /// </summary>
    public class PaperHud : MonoBehaviour
    {
        public GameController game;
        public SunController sun;
        public ShadowPlayer player;
        public Camera cam;
        public Camera preview;
        public RoomEditor editor;

        [Header("This room")]
        public int number;
        public string roomName = "";
        public string line = "";

        const string LearnedKey = "BorrowedShadow.Learned.";
        static readonly HashSet<string> learnedThisRun = new HashSet<string>();
        static readonly Color Ink = new Color32(62, 46, 36, 255);
        static readonly Color SoftInk = new Color32(112, 94, 78, 255);
        static readonly Color Brass = new Color32(184, 140, 72, 255);
        static readonly Color Cream = new Color32(246, 238, 218, 255);
        static readonly float[] HoleAngles = { 156.2f, 123.1f, 90f, 56.9f, 23.8f };
        const float ArchW = 445f, ArchH = 270f, ArchCX = 224.5f, ArchCY = 217.2f, ArchR = 189.7f, ArchFeet = 252f;
        // the polaroid frame (Hud/polaroid.png, 295 x 309) and its window
        const float PolW = 295f, PolH = 309f, WinX0 = 24f, WinY0 = 25f, WinX1 = 271f, WinY1 = 228f;
        static readonly Color[] SunTints =
        {
            new Color(1f, .95f, .80f), new Color(1f, .92f, .62f), new Color(1f, .86f, .42f), new Color(1f, .72f, .36f), new Color(1f, .52f, .36f),
        };

        Texture2D paper, photo, pin, keycap, tape, arch, peg, star, glow, scrap, polaroid, bulb;
        readonly Texture2D[] suns = new Texture2D[5];
        GUIStyle paperStyle, keyStyle, hand, handSmall, serifNumber, foldNumber, serifLine, keyLabel, keyLabelSmall, cardTitle, cardKey, cardText, buttonText, tagText, tagRight;
        float startTime, walkHeld, bumpAt = -10f, reasonUntil = -10f;
        int bumpDir, startStage;
        readonly Dictionary<string, float> learnedAt = new Dictionary<string, float>();

        public bool Paused { get; private set; }
        /// <summary>Multiplies the alpha of everything Tint and Draw put down (the time arch fades on the wall).</summary>
        static float Fade = 1f;
        float archFade = 1f;
        GUIStyle polaroidStyle;
        bool pausedEditing, pausedControl, pausedSun;

        float S => Screen.height / 900f;
        float PageW => Screen.width / S;

        void Start()
        {
            startTime = Time.time;
            startStage = sun != null ? sun.stage : 0;
            paper = Load("paper"); photo = Load("photo"); pin = Load("pin"); keycap = Load("keycap"); tape = Load("tape");
            arch = Load("arch"); peg = Load("peg"); star = Load("star"); glow = Load("glow");
            scrap = Load("scrap"); polaroid = Load("polaroid"); bulb = Load("bulb");
            for (int i = 0; i < suns.Length; i++) suns[i] = Load("sun_" + i);
            if (player != null) player.Jumped += () => Learn("jump");
            if (preview != null) preview.rect = new Rect(1f - 0.185f - 0.03f, 0.075f, 0.185f, 0.185f);
        }

        static Texture2D Load(string name) => Resources.Load<Texture2D>("Hud/" + name) ?? Texture2D.whiteTexture;

        // ---------------------------------------------------------------- learning the keys (one time each)

        bool Learned(string key) => learnedThisRun.Contains(key) || (!AutoDemo.Active && PlayerPrefs.GetInt(LearnedKey + key, 0) == 1);

        void Learn(string key)
        {
            if (Learned(key)) return;
            learnedThisRun.Add(key);
            learnedAt[key] = Time.unscaledTime;
            if (!AutoDemo.Active) { PlayerPrefs.SetInt(LearnedKey + key, 1); PlayerPrefs.Save(); }
        }

        /// <summary>1 while the key is still to be learned, fading to 0 just after it is.</summary>
        float KeyAlpha(string key)
        {
            if (!Learned(key)) return 1f;
            return learnedAt.TryGetValue(key, out float t) ? Mathf.Clamp01(1f - (Time.unscaledTime - t) / .5f) : 0f;
        }

        void Update()
        {
            if (game == null) return;
            var mode = game.Mode;
            if (mode == GameMode.Wall && Mathf.Abs(GameInput.Move) > .5f) { walkHeld += Time.deltaTime; if (walkHeld > .35f) Learn("walk"); }
            if (mode == GameMode.Wall) Learn("shift");
            if (player != null && player.Climbing) Learn("climb");
            if (sun != null && sun.stage != startStage) Learn("time");
            if (GameInput.PreviewTogglePressed) Learn("tab");

            // pressing Q / E into an hour this room cannot reach: the sun nudges that way and the reason shows
            if (sun != null && sun.inputEnabled && !Paused)
            {
                if (GameInput.SunPrev && sun.stage > 0 && !sun.IsAllowed(sun.stage - 1)) Bump(-1);
                if (GameInput.SunNext && sun.stage < sun.StageCount - 1 && !sun.IsAllowed(sun.stage + 1)) Bump(1);
            }
        }

        void Bump(int dir)
        {
            bumpDir = dir;
            bumpAt = Time.unscaledTime;
            reasonUntil = Time.unscaledTime + 2.6f;
        }

        // ---------------------------------------------------------------- pause

        public void TogglePause()
        {
            if (Paused) Resume();
            else
            {
                Paused = true;
                Time.timeScale = 0f;
                if (editor != null) { pausedEditing = editor.editingEnabled; editor.editingEnabled = false; }
                if (player != null) { pausedControl = player.HasControl; if (pausedControl) player.SetControl(false); }
                if (sun != null) { pausedSun = sun.inputEnabled; sun.inputEnabled = false; }
            }
        }

        void Resume()
        {
            Paused = false;
            Time.timeScale = 1f;
            if (editor != null) editor.editingEnabled = pausedEditing;
            if (player != null && pausedControl) player.SetControl(true);
            if (sun != null) sun.inputEnabled = pausedSun;
        }

        void Leave(bool toRooms)
        {
            Time.timeScale = 1f;
            Paused = false;
            MainMenu.OpenRoomsNext = toRooms;
            SceneManager.LoadScene(game.menuScene);
        }

        void OnDestroy() { if (Paused) Time.timeScale = 1f; }

        // ---------------------------------------------------------------- drawing

        void EnsureStyles()
        {
            if (paperStyle != null) return;
            paperStyle = new GUIStyle { border = new RectOffset(30, 30, 30, 30) };
            paperStyle.normal.background = paper;
            keyStyle = new GUIStyle { border = new RectOffset(34, 34, 32, 44) };
            keyStyle.normal.background = keycap;
            var handFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe Print", "Segoe Script", "Georgia" }, 40);
            var serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 32);
            var sans = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 24);
            hand = Style(handFont, 38, Ink);
            handSmall = Style(handFont, 24, Ink, anchor: TextAnchor.MiddleCenter);
            serifNumber = Style(serif, 34, Brass);
            serifLine = Style(serif, 21, SoftInk, FontStyle.Italic);
            keyLabel = Style(sans, 24, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            keyLabelSmall = Style(sans, 20, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            foldNumber = Style(serif, 24, Brass, anchor: TextAnchor.MiddleCenter);
            cardTitle = Style(serif, 52, Ink, FontStyle.Italic, TextAnchor.MiddleCenter);
            cardKey = Style(sans, 22, Ink, FontStyle.Bold, TextAnchor.MiddleRight);
            cardText = Style(serif, 23, SoftInk, FontStyle.Italic);
            buttonText = Style(handFont, 26, Ink, anchor: TextAnchor.MiddleCenter);
            tagText = Style(serif, 20, Ink, FontStyle.Italic);
            tagRight = Style(serif, 20, Ink, FontStyle.Italic, TextAnchor.MiddleRight);
        }

        static GUIStyle Style(Font f, int size, Color c, FontStyle w = FontStyle.Normal, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var s = new GUIStyle { font = f, fontSize = size, fontStyle = w, alignment = anchor, clipping = TextClipping.Overflow };
            s.normal.textColor = c;
            return s;
        }

        void OnGUI()
        {
            if (game == null) return;
            EnsureStyles();
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(S, S, 1f));
            var mode = game.Mode;
            bool roomSide = mode == GameMode.Room || mode == GameMode.ToRoom || mode == GameMode.Cutscene;

            if (mode != GameMode.Won)
            {
                if (preview != null && preview.enabled) Polaroid();
                // on the wall the hour cannot change: the arch steps back so a door up in that corner stays visible
                archFade = Mathf.MoveTowards(archFade, mode == GameMode.Wall || mode == GameMode.ToWall ? .35f : 1f, Time.unscaledDeltaTime * 3f);
                Fade = archFade;
                var keep = GUI.color;
                GUI.color = new Color(1, 1, 1, archFade);
                TimeArch(mode == GameMode.Room && !Paused);
                GUI.color = keep;
                Fade = 1f;
                RoomNote();
                Keycaps(mode, roomSide);
                if (mode == GameMode.Room && !Paused) HoverTag();
            }
            if (Paused) PauseCard();
            GUI.matrix = matrix;
        }

        // ---- the room's note: drops in, rests, then flies into the corner and stays folded there

        void RoomNote()
        {
            float t = Time.time - startTime;
            Vector2 size = NoteSize();
            var full = new Rect(PageW / 2 - size.x / 2, 22, size.x, size.y);
            var folded = new Rect(14, 12, 66, 52);
            if (t < 4.2f)
            {
                if (t < .25f) return;
                Rect r = full;
                if (t < .65f) r.y = Mathf.Lerp(-size.y - 20, full.y, 1f - Mathf.Pow(1f - (t - .25f) / .4f, 3f));
                float fly = Mathf.Clamp01((t - 3.6f) / .6f);
                if (fly > 0f)
                {
                    float e = fly * fly;
                    r = new Rect(Vector2.Lerp(full.position, folded.position, e), Vector2.Lerp(full.size, folded.size, e));
                    if (fly > .6f) { FoldedNote(folded); return; }
                }
                DrawNote(r, -1.5f, fly < .25f);
                return;
            }
            Vector2 mouse = PagePointer();
            if (folded.Contains(mouse))
                DrawNote(new Rect(14, 12, size.x, size.y), 0f, true);
            else
                FoldedNote(folded);
            GameCursor.MarkHover(folded);
        }

        Vector2 NoteSize()
        {
            float w = Mathf.Max(serifNumber.CalcSize(new GUIContent("00")).x + 24 + hand.CalcSize(new GUIContent(roomName)).x,
                serifLine.CalcSize(new GUIContent(line)).x) + 72;
            return new Vector2(Mathf.Clamp(w, 300, PageW - 80), string.IsNullOrEmpty(line) ? 96 : 142);
        }

        void DrawNote(Rect r, float angle, bool withText)
        {
            var m = GUI.matrix;
            Shadow(r, 6, 10, .32f);
            Draw(paperStyle, r, Color.white);
            Tint(pin, new Rect(r.center.x - 15, r.y - 8, 30, 30), Color.white);
            if (withText && r.height > 90)
            {
                float x = r.x + 34;
                GUI.Label(new Rect(x, r.y + 22, 60, 50), number.ToString("00"), serifNumber);
                GUI.Label(new Rect(x + serifNumber.CalcSize(new GUIContent("00")).x + 20, r.y + 14, r.width, 60), roomName, hand);
                if (!string.IsNullOrEmpty(line)) GUI.Label(new Rect(x + 2, r.y + 86, r.width, 34), line, serifLine);
            }
            GUI.matrix = m;
        }

        void FoldedNote(Rect r)
        {
            var m = GUI.matrix;
            Shadow(r, 4, 7, .3f);
            Draw(paperStyle, r, Color.white);
            // the folded-down corner
            Line(new Vector2(r.xMax - 20, r.y + 2), new Vector2(r.xMax - 2, r.y + 20), 2, new Color32(196, 180, 150, 255));
            GUI.Label(r, number.ToString("00"), foldNumber);
            GUI.matrix = m;
        }

        // ---- one-time keycaps beside the thing they work on

        void Keycaps(GameMode mode, bool roomSide)
        {
            if (Paused) return;
            if (mode == GameMode.Wall && player != null)
            {
                Bounds b = player.WorldBounds;
                Vector2 left = ToPage(new Vector3(b.min.x, b.center.y, b.center.z));
                Vector2 right = ToPage(new Vector3(b.max.x, b.center.y, b.center.z));
                Vector2 top = ToPage(new Vector3(b.center.x, b.max.y, b.center.z));
                float a = KeyAlpha("walk");
                if (a > 0f) { Key(new Vector2(left.x - 42, left.y), "A", a); Key(new Vector2(right.x + 42, right.y), "D", a); }
                float j = KeyAlpha("jump");
                if (j > 0f) Key(new Vector2(top.x, top.y - 44), "Space", j, 128);
                float c = KeyAlpha("climb");
                if (c > 0f && NearLadder(b, out float ladderX))
                    Key(ToPage(new Vector3(ladderX, b.max.y + .35f, b.center.z)) + new Vector2(52, 0), "W", c);
            }
            if (roomSide)
            {
                float q = KeyAlpha("time");
                if (q > 0f)
                {
                    Rect a = ArchRect();
                    Key(new Vector2(a.x + 18, a.yMax + 30), "Q", q);
                    Key(new Vector2(a.xMax - 18, a.yMax + 30), "E", q);
                }
                float s = KeyAlpha("shift");
                if (s > 0f && preview != null && preview.enabled)
                {
                    Rect p = PreviewRect();
                    Key(new Vector2(p.x - 84, p.center.y), "Shift", s, 104);
                    GUI.color = new Color(1, 1, 1, s);
                    GUI.Label(new Rect(p.x - 230, p.center.y + 30, 216, 30), "step into the shadow", tagRight);
                    GUI.color = Color.white;
                }
                // once Shift is learned, the same spot teaches Tab: the photo can be put away (one time, like the others)
                float tb = KeyAlpha("tab");
                if (s <= 0f && tb > 0f && preview != null && preview.enabled)
                {
                    Rect p = PreviewRect();
                    Key(new Vector2(p.x - 84, p.center.y), "Tab", tb, 84);
                    GUI.color = new Color(1, 1, 1, tb);
                    GUI.Label(new Rect(p.x - 230, p.center.y + 30, 216, 30), "put the photo away", tagRight);
                    GUI.color = Color.white;
                }
            }
        }

        bool NearLadder(Bounds b, out float x)
        {
            x = 0f;
            foreach (var r in player.Ladders)
            {
                float cx = r.center.x;
                if (Mathf.Abs(cx - b.center.x) < 1.1f && b.min.y < r.yMax && b.max.y + .4f > r.yMin) { x = cx; return true; }
            }
            return false;
        }

        void Key(Vector2 centre, string label, float alpha, float width = 54)
        {
            var r = new Rect(centre.x - width / 2, centre.y - 27, width, 56);
            Shadow(r, 3, 6, .28f * alpha);
            Draw(keyStyle, r, new Color(1, 1, 1, alpha), .45f);
            GUI.color = new Color(1, 1, 1, alpha);
            GUI.Label(new Rect(r.x, r.y - 3, r.width, r.height), label, label.Length > 1 ? keyLabelSmall : keyLabel);
            GUI.color = Color.white;
        }

        // ---- the time of day: a paper sun on a pinned paper arch

        Rect ArchRect() => new Rect(PageW - 24 - 300, 14, 300, 300 * ArchH / ArchW);

        Vector2 HolePoint(Rect a, float angle)
        {
            float k = a.width / ArchW;
            return new Vector2(a.x + k * (ArchCX + ArchR * Mathf.Cos(angle * Mathf.Deg2Rad)),
                a.y + k * (ArchCY - ArchR * Mathf.Sin(angle * Mathf.Deg2Rad)));
        }

        static float AngleAt(float t)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(t), 0, HoleAngles.Length - 1), j = Mathf.Min(i + 1, HoleAngles.Length - 1);
            return Mathf.Lerp(HoleAngles[i], HoleAngles[j], t - i);
        }

        void TimeArch(bool clickable)
        {
            if (sun == null) return;
            Rect a = ArchRect();
            float horizon = a.y + a.width / ArchW * ArchFeet;
            Tint(arch, new Rect(a.x + 4, a.y + 6, a.width, a.height), new Color(.12f, .08f, .05f, .3f));
            Tint(arch, a, Color.white);
            Line(new Vector2(a.x - 18, horizon + 3), new Vector2(a.xMax + 18, horizon + 3), 2, new Color32(150, 128, 104, 230));

            for (int i = 0; i < sun.StageCount && i < HoleAngles.Length; i++)
            {
                Vector2 h = HolePoint(a, HoleAngles[i]);
                var hit = new Rect(h.x - 20, h.y - 20, 40, 40);
                if (!sun.IsAllowed(i))
                {
                    // a scrap of curtain over an hour this room never gets, crossed out in pencil
                    var m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(-8f + i * 5f, h);
                    Tint(scrap, new Rect(h.x - 18, h.y - 15, 36, 30), Color.white);
                    GUI.matrix = m;
                }
                if (clickable && GameCursor.Button(hit))
                {
                    if (sun.IsAllowed(i)) sun.SetStage(i);
                    else Bump(i < sun.stage ? -1 : 1);
                }
            }

            // the sun, nudging toward a locked hour when bumped; at dusk it sinks behind the pencil horizon
            float t = sun.TimePosition;
            float k = Mathf.Clamp01((Time.unscaledTime - bumpAt) / .38f);
            float nudge = k < 1f ? Mathf.Sin(k * Mathf.PI) * .32f * bumpDir : 0f;
            Vector2 p = HolePoint(a, AngleAt(Mathf.Clamp(t + nudge, 0, sun.StageCount - 1)));
            float size = Mathf.Lerp(42f, 56f, 1f - Mathf.Abs(t - 2f) / 2f);
            float sink = Mathf.Clamp01(t - 3f) * size * .55f;
            // one paper sun per hour (pale dawn .. deep-red dusk), cross-faded while it slides
            int i0 = Mathf.Clamp(Mathf.FloorToInt(t), 0, suns.Length - 1), i1 = Mathf.Min(i0 + 1, suns.Length - 1);
            float f = Mathf.Clamp01(t - i0);
            var sunRect = new Rect(p.x - size / 2, p.y - size / 2 + sink, size, size);
            GUI.BeginGroup(new Rect(0, 0, PageW, horizon + 2));
            Tint(suns[i0], sunRect, new Color(1, 1, 1, 1f - f));
            if (f > 0f) Tint(suns[i1], sunRect, new Color(1, 1, 1, f));
            GUI.EndGroup();

            GUI.Label(new Rect(a.x, horizon + 6, a.width, 40), sun.StageName(sun.stage), handSmall);

            if (Time.unscaledTime < reasonUntil && !string.IsNullOrEmpty(sun.lockedReason))
            {
                var size2 = serifLine.CalcSize(new GUIContent(sun.lockedReason));
                var r = new Rect(a.center.x - size2.x / 2 - 26, horizon + 52, size2.x + 52, 58);
                r.x = Mathf.Clamp(r.x, 16f, PageW - 16f - r.width);   // the arch sits in the corner: keep the note on screen
                float fade = Mathf.Clamp01((reasonUntil - Time.unscaledTime) / .4f);
                var m = GUI.matrix;
                Shadow(r, 4, 7, .3f * fade);
                Draw(paperStyle, r, new Color(1, 1, 1, fade));
                Tint(pin, new Rect(r.center.x - 12, r.y - 8, 24, 24), new Color(1, 1, 1, fade));
                GUI.color = new Color(1, 1, 1, fade);
                GUI.Label(new Rect(r.x + 26, r.y + 10, r.width, 40), sun.lockedReason, serifLine);
                GUI.color = Color.white;
                GUI.matrix = m;
            }
        }

        // ---- the wall preview: a polaroid clipped to a short string of fairy lights

        Rect PreviewRect()
        {
            Rect v = preview.rect;
            return new Rect(v.x * Screen.width / S, (1f - v.y - v.height) * Screen.height / S, v.width * Screen.width / S, v.height * Screen.height / S);
        }

        void Polaroid()
        {
            Rect img = PreviewRect();
            // ChatGPT's polaroid frame, nine-sliced so its window sits on the live picture and its borders keep their size
            const float k = .62f;
            var frame = new Rect(img.x - WinX0 * k, img.y - WinY0 * k, img.width + (WinX0 + PolW - WinX1) * k, img.height + (WinY0 + PolH - WinY1) * k);
            if (polaroidStyle == null)
            {
                polaroidStyle = new GUIStyle { border = new RectOffset((int)WinX0, (int)(PolW - WinX1), (int)WinY0, (int)(PolH - WinY1)) };
                polaroidStyle.normal.background = polaroid;
            }
            // the string, sagging between two points past the photo's corners, with warm bulbs
            Vector2 s0 = new Vector2(frame.x - 70, frame.y - 30), s1 = new Vector2(frame.xMax + 60, frame.y - 46);
            Vector2 prev = s0;
            for (int i = 1; i <= 24; i++)
            {
                float u = i / 24f;
                Vector2 q = Vector2.Lerp(s0, s1, u) + new Vector2(0, 34f * 4f * u * (1f - u));
                Line(prev, q, 2.5f, new Color32(52, 42, 36, 255));
                prev = q;
            }
            foreach (float u in new[] { .1f, .33f, .72f, .93f })
            {
                Vector2 q = Vector2.Lerp(s0, s1, u) + new Vector2(0, 34f * 4f * u * (1f - u) + 9);
                float flicker = .8f + .2f * Mathf.Sin(Time.unscaledTime * 2.3f + u * 9f);
                Tint(glow, new Rect(q.x - 26, q.y - 12, 52, 52), new Color(1f, .82f, .5f, .7f * flicker));
                Tint(bulb, new Rect(q.x - 9, q.y - 6, 18, 30), Color.white);
            }
            // the frame's window is see-through: the live picture shows in the middle
            Draw(polaroidStyle, new Rect(frame.x + 5, frame.y + 8, frame.width, frame.height), new Color(.12f, .08f, .05f, .3f), k);
            Draw(polaroidStyle, frame, Color.white, k);
            GUI.Label(new Rect(frame.x, img.yMax + 6, frame.width, frame.yMax - img.yMax - 10), "the wall", handSmall);
            Tint(star, new Rect(frame.xMax - 38, frame.yMax - 40, 24, 22), Color.white);
            Tint(peg, new Rect(frame.center.x - 9, frame.y - 32, 18, 56), Color.white);
        }

        // ---- the tag beside the cursor in the room (what you are pointing at)

        void HoverTag()
        {
            if (editor == null) return;
            bool hoverRope = editor.HoveredRope != null && editor.PullingRope == null;
            if (!hoverRope && (editor.Hovered == null || editor.Dragging != null)) return;
            string label = hoverRope ? "Rope · pull it down" : editor.Hovered.displayName + (editor.Hovered.movable ? " · drag me" : " · fixed");
            Vector2 m = PagePointer();
            Vector2 size = tagText.CalcSize(new GUIContent(label));
            float x = Mathf.Min(m.x + GameCursor.Reach / S + 14, PageW - size.x - 40), y = m.y - 22;
            if (preview != null && preview.enabled)
            {
                Rect p = PreviewRect();
                if (x + size.x + 30 > p.x - 20 && y + 40 > p.y - 60) y = p.y - 110;
            }
            var r = new Rect(x, y, size.x + 30, 40);
            Shadow(r, 3, 5, .25f);
            Draw(paperStyle, r, Color.white);
            GUI.Label(new Rect(r.x + 15, r.y + 2, size.x + 4, 36), label, tagText);
        }

        // ---- Esc: the room dims and a card with every key lies on top

        void PauseCard()
        {
            Fill(new Rect(0, 0, PageW, 900), new Color(.05f, .06f, .08f, .55f));
            var r = new Rect(PageW / 2 - 290, 60, 580, 680);
            var m = GUI.matrix;
            Shadow(r, 8, 14, .5f);
            Draw(paperStyle, r, Color.white);
            Tint(pin, new Rect(r.center.x - 15, r.y - 10, 30, 30), Color.white);
            GUI.Label(new Rect(r.x, r.y + 30, r.width, 70), "Paused", cardTitle);
            Line(new Vector2(r.center.x - 80, r.y + 104), new Vector2(r.center.x + 80, r.y + 104), 2, new Color32(196, 160, 98, 255));
            string[,] rows =
            {
                { "A / D", "walk" }, { "Space", "jump" }, { "W / S", "climb a rope's shadow" }, { "Shift", "room / shadow" },
                { "Q / E", "time of day" }, { "Mouse", "drag furniture, pull ropes" }, { "Tab", "wall preview" }, { "R", "start the room again" },
            };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float y = r.y + 128 + i * 42;
                GUI.Label(new Rect(r.x + 40, y, 170, 36), rows[i, 0], cardKey);
                GUI.Label(new Rect(r.x + 232, y, 320, 36), rows[i, 1], cardText);
            }
            GUI.matrix = m;
            MusicRow(new Rect(r.x + 40, r.y + 128 + rows.GetLength(0) * 42 + 14, 500, 36));
            string[] labels = { "Resume", "Rooms", "Title" };
            for (int i = 0; i < 3; i++)
            {
                var b = new Rect(r.x + 44 + i * 172, r.y + 568, 150, 62);
                bool over = b.Contains(PagePointer());
                Fill(b, new Color32(96, 70, 50, 255));
                Fill(new Rect(b.x + 2, b.y + 2, b.width - 4, b.height - 4), i == 0 || over ? new Color32(238, 212, 150, 255) : new Color32(234, 224, 200, 255));
                GUI.Label(b, labels[i], buttonText);
                if (GameCursor.Button(b))
                {
                    if (i == 0) Resume();
                    else Leave(i == 1);
                }
            }
        }

        /// <summary>The music volume (moved here from the menu's footer): a brass line and a paper knob.</summary>
        void MusicRow(Rect row)
        {
            GUI.Label(new Rect(row.x, row.y, 170, row.height), "Music", cardKey);
            var control = new Rect(row.x + 192, row.y + 6, 268, 24);
            GameCursor.MarkHover(control);
            if (sliderTrack == null)
            {
                sliderTrack = new GUIStyle(GUIStyle.none) { fixedHeight = 24 };
                sliderThumb = new GUIStyle(GUIStyle.none) { fixedWidth = 20, fixedHeight = 24 };
            }
            float value = GUI.HorizontalSlider(control, MusicPlayer.Volume, 0f, 1f, sliderTrack, sliderThumb);
            if (!Mathf.Approximately(value, MusicPlayer.Volume)) MusicPlayer.Volume = value;
            float start = control.x + 10, end = control.xMax - 10, knob = Mathf.Lerp(start, end, value), y = control.center.y;
            Fill(new Rect(start, y - 1, end - start, 3), new Color(.45f, .36f, .28f, .35f));
            Fill(new Rect(start, y - 1, knob - start, 3), new Color32(196, 160, 98, 255));
            Fill(new Rect(knob - 7, y - 9, 14, 18), new Color32(96, 70, 50, 255));
            Fill(new Rect(knob - 5, y - 7, 10, 14), new Color32(238, 212, 150, 255));
            GUI.Label(new Rect(control.xMax + 8, row.y, 60, row.height), Mathf.RoundToInt(value * 100) + "%", cardText);
        }

        GUIStyle sliderTrack, sliderThumb;

        // ---------------------------------------------------------------- helpers

        Vector2 ToPage(Vector3 world)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            return new Vector2(s.x, Screen.height - s.y) / S;
        }

        Vector2 PagePointer()
        {
            Vector2 p = GameInput.MousePosition;
            return new Vector2(p.x, Screen.height - p.y) / S;
        }

        void Shadow(Rect r, float dx, float dy, float alpha)
        {
            if (alpha <= 0f) return;
            Draw(paperStyle, new Rect(r.x + dx, r.y + dy, r.width, r.height), new Color(.12f, .08f, .05f, alpha));
        }

        /// <summary>Nine-slice a style's background by hand (GUIStyle.Draw also repeats the last label's text here).</summary>
        static void Draw(GUIStyle style, Rect r, Color c, float borderScale = 1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            var tex = style.normal.background;
            if (tex == null) return;
            var b = style.border;
            float tw = tex.width, th = tex.height, k = borderScale;
            float[] xs = { r.x, r.x + Mathf.Min(b.left * k, r.width / 2), r.xMax - Mathf.Min(b.right * k, r.width / 2), r.xMax };
            float[] ys = { r.y, r.y + Mathf.Min(b.top * k, r.height / 2), r.yMax - Mathf.Min(b.bottom * k, r.height / 2), r.yMax };
            float[] us = { 0f, b.left / tw, 1f - b.right / tw, 1f };
            float[] vs = { 1f, 1f - b.top / th, b.bottom / th, 0f };
            var old = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * Fade);
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    var dst = Rect.MinMaxRect(xs[i], ys[j], xs[i + 1], ys[j + 1]);
                    if (dst.width <= 0 || dst.height <= 0) continue;
                    GUI.DrawTextureWithTexCoords(dst, tex, Rect.MinMaxRect(us[i], vs[j + 1], us[i + 1], vs[j]));
                }
            GUI.color = old;
        }

        static void Tint(Texture tex, Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * Fade);
            GUI.DrawTexture(r, tex);
            GUI.color = old;
        }

        static void Fill(Rect r, Color c) => Tint(Texture2D.whiteTexture, r, c);

        static void Line(Vector2 a, Vector2 b, float w, Color c)
        {
            var m = GUI.matrix;
            var d = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - w / 2, d.magnitude, w), c);
            GUI.matrix = m;
        }
    }
}
