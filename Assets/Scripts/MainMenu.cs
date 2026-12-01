using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorrowedShadow
{
    /// <summary>
    /// An illustrated cover and the bedroom scroll for choosing a room (see ScrollMap).
    /// The scroll is unrolled up to the first room not yet cleared; rooms you have finished get a tick.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public SunController sun;
        public string[] scenes =
        {
            "Room01", "Room02", "Room03", "Room04", "Room05", "Room06", "Room07", "Room08",
            "Room09", "Room10", "Room11", "Room12", "Room13", "Room14", "Room15", "Room16",
            "Room17", "Room18", "Room19", "Room20",
        };
        public string[] roomNames =
        {
            "Shadow Steps", "The Rope", "Wait for the Sun", "The Curtain", "Push It Back",
            "One Behind the Other", "The Screen", "Behind the Beds", "The Right Hour", "Build It Twice",
            "The Hidden Rope", "Two Walls", "Don't Pull Yet", "Far and Slanted", "Three Ropes",
            "Behind the Curtain", "The Screen Walks", "Both Sides", "One Wardrobe", "Home",
        };
        public string[] roomHints =
        {
            "The closer to the wall, the higher the shadow",
            "Pull the rope down. Its shadow is a ladder",
            "Stand on the plank and let the sun move the rope",
            "One pull opens the curtain and lowers a plank",
            "Too tall by the wall? Pull it out a little",
            "Two shelves, one height. Put one further back",
            "The screen's shadow walks with the sun",
            "The beds keep you from the wall. Wait for the morning",
            "The right hour, and the right distance from the wall",
            "Over the wall, then bring the steps along",
            "A rope hides behind the bookshelf",
            "Two walls. Carry the steps over twice",
            "One plank would block the climb. Pull it later",
            "One wardrobe, two jobs",
            "Three ropes. One of them does harm",
            "The step you need is behind the curtain",
            "Up at dusk, down at dawn",
            "A morning rope, an evening rope",
            "Only one wardrobe",
            "The last fold. Everything you have learned",
        };
        public Texture2D[] thumbnails = new Texture2D[0];
        public string musicCredit = "Music · 7T";
        public float sunStepSeconds = 5f;

        const string ClearedKey = "BorrowedShadow.Cleared.";

        enum Page { Main, Levels }
        Page page = Page.Main;
        float nextSun;
        int sunDir = -1;
        int mainSelection, selectedRoom, firstUncleared, clearedCount;
        readonly ScrollMap map = new ScrollMap();
        readonly TitleDesk desk = new TitleDesk();
        TitleStage stage;
        /// <summary>The camera between the title (0, eye level with the desk) and the scroll (1, straight down).</summary>
        float camT, camGoal;
        /// <summary>After the camera settles over the desk, the scroll's painting grows to fill the page (0..1).</summary>
        float fillT;
        const float FillSeconds = .55f;
        Texture2D slipPlain, slipPin;
        const float CameraSeconds = 1.9f;
        bool continueAfterOpening;
        float openedAt;
        int demoCleared = -1; // -cleared N: pretend rooms 1..N are cleared (auto-demo shots only, nothing saved)
        bool[] cleared;
        Vector2 lastPointer = new Vector2(-10000, -10000);
        bool pointerMoved;

        public Texture2D titleIllustration;

        GUIStyle coverTitle, coverItalic, story, display, contents, puppetName, puppetNumber, actName, hint, buttonLight, buttonDark;
        GUIStyle smallLight, sliderTrack, sliderThumb, slipText;
        static readonly Color Ink = new Color32(32, 55, 51, 255);
        static readonly Color DarkInk = new Color32(19, 40, 38, 255);
        static readonly Color SlipInk = new Color32(62, 46, 36, 255);   // the station slips' own ink
        static readonly Color Paper = new Color32(251, 237, 207, 255);
        static readonly Color Brass = new Color32(222, 186, 126, 255);
        static readonly Color Umber = new Color32(91, 72, 51, 255);

        /// <summary>Stations showing on the scroll: every room up to the first one not cleared, and that one.</summary>
        int Unlocked => Mathf.Min(firstUncleared < 0 ? scenes.Length : firstUncleared + 1, ScrollMap.StationCount);

        /// <summary>Set by the pause card's "Rooms": the menu opens straight on the scroll.</summary>
        public static bool OpenRoomsNext;
        /// <summary>Set by a won room (0-based): the menu opens on the scroll, the kid at that room's station.</summary>
        public static int ArrivedFrom = -1;
        int arriveFrom = -1;
        float arriveAt;

        public static bool IsCleared(string scene) => PlayerPrefs.GetInt(ClearedKey + scene, 0) == 1;

        public static void MarkCleared(string scene)
        {
            PlayerPrefs.SetInt(ClearedKey + scene, 1);
            PlayerPrefs.Save();
        }

        void ReadProgress()
        {
            clearedCount = 0;
            firstUncleared = -1;
            cleared = new bool[scenes.Length];
            for (int i = 0; i < scenes.Length; i++)
            {
                cleared[i] = demoCleared >= 0 ? i < demoCleared : IsCleared(scenes[i]);
                if (cleared[i]) clearedCount++;
                else if (firstUncleared < 0) firstUncleared = i;
            }
            selectedRoom = Mathf.Max(firstUncleared, 0);
        }

        void Start()
        {
            if (sun != null) sun.inputEnabled = false;
            nextSun = Time.time + 2.5f;
            map.LoadArt();
            KnownRoomNames = roomNames;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-autodemo") demo = true;
                if (args[i] == "-menushots") { demo = true; menuOnly = true; }
                if (args[i] == "-uishots") demo = true; // menu shots, then Room 01's AutoDemo takes the in-game ones
                if (args[i] == "-shotdir" && i + 1 < args.Length) shotDir = args[i + 1];
                if (args[i] == "-from" && i + 1 < args.Length && int.TryParse(args[i + 1], out int from)) demoFrom = Mathf.Clamp(from - 1, 0, scenes.Length - 1);
                if (args[i] == "-cleared" && i + 1 < args.Length && int.TryParse(args[i + 1], out int n)) demoCleared = Mathf.Clamp(n, 0, scenes.Length);
            }
            ReadProgress();
            desk.Load();
            stage = new GameObject("Title stage").AddComponent<TitleStage>();
            stage.Build(sun);
            map.Open(Unlocked, Unlocked - 1);
            if (OpenRoomsNext) { OpenRoomsNext = false; OpenLevels(); camT = 1f; fillT = 1f; }
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "-arrive" && i + 1 < args.Length && int.TryParse(args[i + 1], out int a)) ArrivedFrom = a - 1;
            if (ArrivedFrom >= 0)
            {
                // just back from a won room: the kid stands at its station, then the roll lets go of the next stretch
                arriveFrom = Mathf.Clamp(ArrivedFrom, 0, Unlocked - 1);
                ArrivedFrom = -1;
                OpenLevels();
                camT = 1f;
                fillT = 1f;
                map.Open(Unlocked, arriveFrom);
                map.Tick(0f, 0);
                arriveAt = Time.unscaledTime;
            }
            if (demo) StartCoroutine(Demo());
        }

        void Update()
        {
            // The sun drifts back and forth across the sky; the shadows on the wall follow it.
            if (sun != null && Time.time > nextSun)
            {
                int s = sun.stage + sunDir;
                if (s < 0 || s >= sun.StageCount) { sunDir = -sunDir; s = sun.stage + sunDir; }
                sun.SetStage(s);
                nextSun = Time.time + sunStepSeconds;
            }

            // the camera glides between the title and the scroll; the rendered wall moves with it
            // opening: camera first, then the painting fills the page; closing: the painting shrinks back first
            float before = camT;
            bool fillGoal = page == Page.Levels && camT >= 1f;
            fillT = Mathf.MoveTowards(fillT, fillGoal ? 1f : 0f, Time.unscaledDeltaTime / FillSeconds);
            if (fillGoal || fillT <= 0f) camT = Mathf.MoveTowards(camT, camGoal, Time.unscaledDeltaTime / CameraSeconds);
            if (before < 1f && camT >= 1f) openedAt = Time.unscaledTime;
            if (continueAfterOpening && page == Page.Levels && camT >= 1f && Time.unscaledTime - openedAt > .7f)
            {
                continueAfterOpening = false;
                Load(map.Target);
                return;
            }
            bool moving = camT != camGoal || (page == Page.Levels ? fillT < 1f : fillT > 0f);
            if (stage != null) stage.SetWallOffset(TitleDesk.WallFoot(Mathf.SmoothStep(0f, 1f, camT)) - 640f);
            if (arriveFrom >= 0 && Time.unscaledTime - arriveAt > 1.9f)
            {
                if (arriveFrom + 1 < map.Unlocked) map.WalkTo(arriveFrom + 1);
                arriveFrom = -1;
            }

            if (GameInput.QuitPressed)
            {
                if (page == Page.Levels) CloseAtlas();
                else if (!moving) Application.Quit();
                return;
            }
            if (moving) return;

            int vertical = GameInput.MenuDownPressed ? 1 : GameInput.MenuUpPressed ? -1 : 0;
            if (page == Page.Main)
            {
                mainSelection = Mathf.Clamp(mainSelection + vertical, 0, 2);
                if (GameInput.ConsumeConfirmPressed()) ActivateMain(mainSelection);
            }
            else if (scenes.Length > 0)
            {
                // A / D (or the arrows) walk the kid along the scroll; holding the key keeps walking
                if (GameInput.MenuLeftPressed) map.Step(-1);
                if (GameInput.MenuRightPressed) map.Step(1);
                float move = GameInput.Move;
                map.Tick(Time.unscaledDeltaTime, move > .5f ? 1 : move < -.5f ? -1 : 0);
                selectedRoom = map.Target;
                if (GameInput.ConsumeConfirmPressed()) Load(map.Target);
            }
        }

        void ActivateMain(int choice)
        {
            // Continue: the scroll unrolls to the newest room and the kid goes straight in. Choose a room: it stays open.
            if (choice == 0) { continueAfterOpening = true; OpenLevels(); }
            else if (choice == 1) OpenLevels();
            else Application.Quit();
        }

        /// <summary>Open the scroll with the kid at the newest open room.</summary>
        void OpenLevels()
        {
            page = Page.Levels;
            map.Open(Unlocked, Unlocked - 1);
            map.Tick(0f, 0);
            selectedRoom = map.Target;
            camGoal = 1f;
        }

        void CloseAtlas()
        {
            page = Page.Main;
            mainSelection = 1;
            continueAfterOpening = false;
            map.Open(Unlocked, Unlocked - 1);   // roll back up from the newest room
            camGoal = 0f;
        }

        public void Load(int index)
        {
            if (index >= 0 && index < scenes.Length) SceneManager.LoadScene(scenes[index]);
        }

        // ---------------------------------------------------------------- drawing

        static GUIStyle Type(Font face, int size, Color color, FontStyle weight = FontStyle.Normal,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var style = new GUIStyle { font = face, fontSize = size, fontStyle = weight, alignment = anchor };
            style.normal.textColor = color;
            return style;
        }

        void EnsureStyles()
        {
            if (coverTitle != null) return;
            var serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Liberation Serif", "Times New Roman" }, 104);
            var sans = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Liberation Sans" }, 24);
            coverTitle = Type(serif, 108, Paper);
            coverItalic = Type(serif, 113, Paper, FontStyle.Italic);
            story = Type(serif, 29, Paper, FontStyle.Italic);
            display = Type(serif, 65, Paper);
            contents = Type(serif, 49, Ink, FontStyle.Italic, TextAnchor.MiddleCenter);
            puppetName = Type(serif, 24, Ink, FontStyle.Normal, TextAnchor.UpperCenter);
            puppetName.wordWrap = true;
            puppetNumber = Type(sans, 17, Umber, FontStyle.Normal, TextAnchor.MiddleCenter);
            actName = Type(sans, 21, Ink, FontStyle.Normal, TextAnchor.MiddleCenter);
            hint = Type(serif, 28, Paper, FontStyle.Italic);
            hint.wordWrap = true;
            buttonLight = Type(sans, 25, Paper);
            buttonDark = Type(sans, 25, Ink);
            smallLight = Type(sans, 19, Paper);
            slipText = Type(sans, 21, SlipInk, FontStyle.Bold);
            sliderTrack = new GUIStyle(GUIStyle.none) { fixedHeight = 24 };
            sliderThumb = new GUIStyle(GUIStyle.none) { fixedWidth = 18, fixedHeight = 24 };
        }

        static void Fill(Rect r, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Stroke(float x, float y, float dx, float dy, float weight, Color color)
        {
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, new Vector2(x, y));
            Fill(new Rect(x, y - weight * .5f, Mathf.Sqrt(dx*dx + dy*dy), weight), color);
            GUI.matrix = matrix;
        }

        static void Arrow(float x, float y, float size, Color color, float direction = 1f)
        {
            Stroke(x - direction*size, y, direction*size*2, 0, 2, color);
            Stroke(x + direction*size, y, -direction*size*.65f, -size*.65f, 2, color);
            Stroke(x + direction*size, y, -direction*size*.65f, size*.65f, 2, color);
        }

        static void Tick(float x, float y, Color color)
        {
            Stroke(x, y, 5, 5, 2.4f, color);
            Stroke(x+5, y+5, 10, -12, 2.4f, color);
        }

        static bool Hit(Rect r) => GameCursor.Button(r);

        /// <summary>The room names as the menu last knew them (the page after a win names the next room).</summary>
        public static string[] KnownRoomNames { get; private set; }

        static void Caption(Rect r, string text, GUIStyle style, Color color)
        {
            Color original = style.normal.textColor;
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = original;
        }

        void OnGUI()
        {
            if (cleared == null) return;
            EnsureStyles();
            var matrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width/1600f, Screen.height/900f);
            float w = Screen.width/scale, h = Screen.height/scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            bool realWall = stage != null && stage.Ready;
            if (!realWall) Fill(new Rect(0,0,w,h), DarkInk);   // otherwise the title camera's wall is behind the page
            var page1600 = Matrix4x4.Scale(new Vector3(scale, scale, 1)) * Matrix4x4.Translate(new Vector3((w-1600)/2, (h-900)/2, 0));
            GUI.matrix = page1600;
            var pointer = Event.current.mousePosition;
            pointerMoved = Event.current.type == EventType.Repaint && (pointer - lastPointer).sqrMagnitude > .5f;
            if (pointerMoved) lastPointer = pointer;

            float k = Mathf.SmoothStep(0f, 1f, camT);
            float unroll = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((camT - .2f) / .75f));
            bool live = camT >= 1f && (page == Page.Levels || fillT > 0f);   // straight down over the desk
            bool settled = page == Page.Levels && camT >= 1f;
            map.FillPage = Mathf.SmoothStep(0f, 1f, fillT);

            // the desk top and the scroll on it, in the camera's perspective
            map.Backdrop = false;
            map.HideScroll = !live && k < .12f;
            map.Interactive = settled;
            map.ShowKid = live;
            map.EdgeOverride = live ? ArrivalEdge() : Mathf.Lerp(ScrollMap.ClosedEdge, map.OpenEdge, unroll);
            map.ViewOverride = live ? (float?)null : Mathf.Lerp(ScrollMap.ClosedView, map.SettledView, unroll);
            map.RollFatOverride = live ? -1f : Mathf.Lerp(1.5f, 1.25f - .45f * map.Unlocked / 15f, unroll);
            int play = -1;
            if (live) { desk.DrawDeskTop(); play = map.Draw(cleared, roomNames, roomHints); }   // straight down: live, it answers the mouse
            else desk.DrawInPerspective(k, page1600, () => { desk.DrawDeskTop(); map.Draw(cleared, roomNames, roomHints); });
            GUI.matrix = page1600;

            // the wall above the desk, the lamp, the title's shadow, the cut-out and the kid on the desk
            float dy = desk.DrawWall(k, Time.unscaledTime, realWall);
            desk.DrawOnDesk(k);
            if (page == Page.Main && camT <= 0f) DrawMain(dy);
            if (settled && fillT >= 1f) DrawLevels(play);
            else if (settled && play >= 0) Load(play);
            if (page == Page.Main && camT <= 0f) DrawFooter();
            GUI.matrix = matrix;
        }

        /// <summary>After a win: the roll lets go of the next stretch (0.5 - 1.8 s after arriving).</summary>
        float? ArrivalEdge()
        {
            if (arriveFrom < 0) return null;
            float from = Mathf.Min(ScrollMap.EdgeWhenNewest(arriveFrom), map.OpenEdge);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - arriveAt - .5f) / 1.3f));
            return Mathf.Lerp(from, map.OpenEdge, t);
        }

        void DrawMain(float dy)
        {
            string start = clearedCount == 0 ? "Start" : firstUncleared < 0 ? "Play again" : "Continue";
            string sub = firstUncleared >= 0 && clearedCount > 0 ? $"Room {firstUncleared + 1:00} · {RoomName(firstUncleared)}" : "";
            // three notes on one rough vertical line round x = 1330, the first a little larger, Quit the smallest
            var primary = new Rect(1180, 128 + dy, 300, sub.Length > 0 ? 116 : 94);
            var atlas = new Rect(1188, 282 + dy, 300, 84);
            var quit = new Rect(1255, 400 + dy, 150, 70);
            Vector2 p = Event.current.mousePosition;
            if (pointerMoved)
            {
                if (primary.Contains(p)) mainSelection = 0;
                else if (atlas.Contains(p)) mainSelection = 1;
                else if (quit.Contains(p)) mainSelection = 2;
            }
            if (desk.Note(primary, start, sub, true, -2.5f, mainSelection == 0)) ActivateMain(0);
            desk.OldPinHoles(new Vector2(atlas.x + 46, atlas.y - 14));
            if (desk.Note(atlas, "Choose a room", "", false, 2f, mainSelection == 1)) ActivateMain(1);
            if (desk.Note(quit, "Quit", "", false, -1.5f, mainSelection == 2)) ActivateMain(2);
        }

        void DrawFooter()
        {
            // the music's credit; the volume lives on the pause card in the rooms now
            const float y = 850;
            float width = smallLight.CalcSize(new GUIContent(musicCredit)).x;
            GUI.Label(new Rect(1500-width,y-17,width+4,38),musicCredit,smallLight);
        }

        /// <summary>The page's top corners: "Title screen" and the count, each on a paper slip like the rooms' own.</summary>
        void DrawLevels(int play)
        {
            if (slipPlain == null)
            {
                slipPlain = Resources.Load<Texture2D>("Scroll/slip_plain");
                slipPin = Resources.Load<Texture2D>("Scroll/slip_pin");
            }
            Vector2 mouse = Event.current.mousePosition;
            var back = new Rect(54, 18, 222, 60);
            bool overBack = back.Contains(mouse);
            Slip(back, -2f, overBack);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(-2f, back.center);
            float lift = overBack ? -3f : 0f;
            Arrow(back.x + 34, back.center.y + 3 + lift, 9, SlipInk, -1);
            GUI.Label(new Rect(back.x + 58, back.y + 3 + lift, 160, back.height), "Title screen", slipText);
            GUI.matrix = m;
            if (Hit(back)) { CloseAtlas(); return; }

            string progress = $"{clearedCount} / {scenes.Length} cleared";
            float pw = slipText.CalcSize(new GUIContent(progress)).x + 48;
            var count = new Rect(1546 - pw, 18, pw, 60);
            Slip(count, 2.5f, false);
            GUIUtility.RotateAroundPivot(2.5f, count.center);
            GUI.Label(new Rect(count.x + 24, count.y + 3, pw, count.height), progress, slipText);
            GUI.matrix = m;
            if (play >= 0) Load(play);
        }

        /// <summary>A paper slip (the station slips' paper, nine-sliced so its inked edge keeps its weight) with its pin.</summary>
        void Slip(Rect r, float tilt, bool lifted)
        {
            if (slipPlain == null || Event.current.type != EventType.Repaint) return;
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(-tilt, r.center);
            if (lifted) r.y -= 3f;
            Vector2 off = lifted ? new Vector2(5, 9) : new Vector2(3, 4);
            NineSlice(slipPlain, new Rect(r.x + off.x, r.y + off.y, r.width, r.height), new Color(.12f, .08f, .06f, lifted ? .4f : .28f));
            NineSlice(slipPlain, r, Color.white);
            if (slipPin != null) { var old = GUI.color; GUI.color = Color.white; GUI.DrawTexture(new Rect(r.center.x - 11, r.y - 7, 22, 17), slipPin); GUI.color = old; }
            GUI.matrix = m;
        }

        static void NineSlice(Texture2D tex, Rect r, Color c)
        {
            const float L = 16, R = 16, T = 28, B = 22, k = .38f;   // texture borders (px) and their size on the page
            float tw = tex.width, th = tex.height;
            float[] xs = { r.x, r.x + L * k, r.xMax - R * k, r.xMax };
            float[] ys = { r.y, r.y + T * k, r.yMax - B * k, r.yMax };
            float[] us = { 0, L / tw, 1 - R / tw, 1 };
            float[] vs = { 1, 1 - T / th, B / th, 0 };
            var old = GUI.color;
            GUI.color = c;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(xs[i], ys[j], xs[i + 1], ys[j + 1]), tex,
                        Rect.MinMaxRect(us[i], vs[j + 1], us[i + 1], vs[j]));
            GUI.color = old;
        }

        string RoomName(int i) => roomNames != null && i < roomNames.Length ? roomNames[i] : scenes[i];

        // ---------------------------------------------------------------- auto-demo (-autodemo)

        bool demo, menuOnly;
        int demoFrom; // -from N: the auto-demo starts at room N and plays on to the end
        string shotDir;
        string ReportPath => Path.Combine(shotDir, "report.txt");

        void Log(string line)
        {
            Debug.Log("[AUTODEMO] " + line);
            File.AppendAllText(ReportPath, line + Environment.NewLine);
        }

        IEnumerator Shot(string name)
        {
            if (Application.isBatchMode)
            {
                if (Snapshot.CanRenderOffscreen) Snapshot.RenderCamerasToPng(Path.Combine(shotDir, name + ".png"));
                yield return null;
                yield break;
            }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, name + ".png"));
            yield return null;
            yield return null;
        }

        /// <summary>Put the bot pointer on a spot of the 1600x900 menu page and check the cursor turns to "hover".</summary>
        IEnumerator PointAt(Vector2 page, string what)
        {
            float scale = Mathf.Min(Screen.width/1600f, Screen.height/900f);
            float w = Screen.width/scale, h = Screen.height/scale;
            Vector2 gui = (new Vector2((w-1600)/2, (h-900)/2) + page) * scale;
            GameInput.BotMouseActive = true;
            GameInput.BotMousePosition = new Vector2(gui.x, Screen.height - gui.y);
            yield return null;
            yield return null;
            yield return null;
            bool ok = GameCursor.Shown && GameCursor.Current == GameCursor.Look.Hover;
            Log((ok ? "PASS  " : "FAIL  ") + $"cursor shows 'hover' over {what} ({GameCursor.Current}, shown {GameCursor.Shown})");
        }

        int walkShot;

        /// <summary>Shots every 0.1 s or so for the walking GIF, for `seconds`.</summary>
        IEnumerator Film(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
            {
                yield return Shot($"walk_{walkShot++:000}");
                yield return new WaitForSecondsRealtime(.07f);
            }
        }

        IEnumerator ScrollWalk()
        {
            int start = map.Target;
            yield return Film(.6f);
            map.Step(-1);                                    // tap A: one station back
            yield return Film(2.0f);
            Log((map.Target == start - 1 && map.Arrived ? "PASS  " : "FAIL  ") + $"tap A walks one station back (at {map.Target + 1})");
            GameInput.BotActive = true;                      // hold A: keeps walking, stops at a station when let go
            GameInput.BotMove = -1f;
            yield return Film(1.9f);
            GameInput.BotMove = 0f;
            yield return Film(1.4f);
            Log((map.Arrived && map.Target < start - 1 ? "PASS  " : "FAIL  ") + $"holding A walks on and stops at a station (at {map.Target + 1})");
            map.WalkTo(start);                               // click the newest slip: the kid walks all the way there
            yield return Film(2.8f);
            Log((map.Target == start && map.Arrived ? "PASS  " : "FAIL  ") + $"clicking a slip walks the kid there (at {map.Target + 1})");
            map.Step(1);                                     // D at the newest room: nowhere further to go
            yield return Film(.5f);
            Log((map.Target == start ? "PASS  " : "FAIL  ") + "D stops at the newest open room");
            GameInput.ResetBot();
            yield return PointAt(map.SlipCentre(map.Target - 1), "an old slip");
            yield return Shot("menu_hover_slip");
            GameInput.BotMouseActive = false;
        }

        IEnumerator Demo()
        {
            AutoDemo.Active = true;
            if (string.IsNullOrEmpty(shotDir)) shotDir = Path.Combine(Application.dataPath, "..", "AutoDemo");
            Directory.CreateDirectory(shotDir);
            File.WriteAllText(ReportPath, "");
            Log("== Menu");
            yield return new WaitForSeconds(1.5f);
            var clip = MusicPlayer.Instance.CurrentClip;
            bool intro = clip != null && clip.name.Contains("Intro");
            Log((intro ? "PASS  " : "FAIL  ") + "the menu plays the Intro music (" + (clip != null ? clip.name : "none") + ")");
            yield return PointAt(new Vector2(1320, 205), "the Continue note");
            yield return Shot("menu_1_main");
            ActivateMain(1);
            if (menuOnly) yield return Film(CameraSeconds + FillSeconds + 0.6f); else yield return new WaitForSeconds(CameraSeconds + FillSeconds + 0.6f);
            Log((map.Loaded ? "PASS  " : "FAIL  ") + "level select shows the scroll, the slips and the kid");
            Log((map.Target == Unlocked - 1 ? "PASS  " : "FAIL  ") + $"the kid starts at the newest open room ({map.Target + 1} of {Unlocked})");
            yield return PointAt(map.SlipCentre(map.Target), "the kid's station slip");
            yield return Shot("menu_2_levels");
            GameInput.BotMouseActive = false;
            if (menuOnly)
            {
                yield return ScrollWalk();
                CloseAtlas();
                yield return new WaitForSeconds(6f);
                yield return Shot("menu_3_main_later");
                Application.Quit();
                yield break;
            }
            Load(demoFrom);
        }
    }
}
