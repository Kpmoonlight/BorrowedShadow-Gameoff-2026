using System.Collections.Generic;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// The level-select page: the bedroom scroll, unrolled up to the newest open room, a station slip for every
    /// open room and the kid standing at one of them. A / D (or the arrows) walk the kid along the footprints
    /// from station to station; holding the key keeps walking; clicking a slip sends the kid there; Enter, or a
    /// click on the slip the kid stands at, plays that room.
    /// Positions are pixels of the painted strip (ArtReview/StripColour/PaperCut/paper_G.png); the view maps them
    /// onto the 1600 x 900 menu page. The kid's route only ever moves right from station 1 to 20, so the kid's
    /// place on it is just a strip x.
    /// </summary>
    public class ScrollMap
    {
        const float BoxX = 15, BoxY = 211, BoxW = 2143, BoxH = 309, Floor = 490;
        const float KDesk = 2.1f, TopDesk = 78f, PageW = 1600f, KidHeight = 55f;
        /// <summary>Full page: the painting fills the 1600 x 900 page; its torn top and bottom edges are cut off.</summary>
        const float CropTop = 7f, CropBottom = 6f, KFull = 900f / (BoxH - CropTop - CropBottom);
        /// <summary>0 = the scroll lies on the desk; 1 = its painting fills the whole page (the level select).</summary>
        public float FillPage;
        float K => Mathf.Lerp(KDesk, KFull, FillPage);
        float Top => Mathf.Lerp(TopDesk, -KFull * CropTop, FillPage);
        const float FrameH = 260f, FrameW = 300f, FrameTall = 330f, FeetX = 150f, FeetY = 312f; // baked kid frames
        const float WalkSpeed = 130f;

        /// <summary>Where the roll stops while station n (1-based) is the newest open one.</summary>
        static readonly float[] Edges =
        {
            162, 272, 375, 474, 585, 702, 770, 915, 1068, 1152, 1247, 1385, 1520, 1627, 1710, 1807, 1887, 1982, 2028, 2158,
        };
        /// <summary>Each room's slip on the paper: x, y, tilt in degrees (counter-clockwise).</summary>
        static readonly Vector3[] Slips =
        {
            new Vector3(140, 400, -6), new Vector3(250, 446, 5), new Vector3(322, 392, -4), new Vector3(452, 446, 4),
            new Vector3(478, 350, -5), new Vector3(680, 446, 4), new Vector3(720, 392, -4), new Vector3(810, 392, 3),
            new Vector3(1046, 446, 4), new Vector3(1130, 446, -3), new Vector3(1186, 392, 4), new Vector3(1305, 352, -4),
            new Vector3(1462, 352, 5), new Vector3(1605, 446, -3), new Vector3(1662, 392, 4), new Vector3(1785, 446, -4),
            new Vector3(1842, 392, 3), new Vector3(1960, 446, -4), new Vector3(2002, 392, 4), new Vector3(2050, 392, -5),
        };
        /// <summary>Where the kid stands at each station (strip x, feet y): 20 rooms, the last one by the little house.</summary>
        static readonly Vector2[] Stands =
        {
            new Vector2(100, 425), new Vector2(215, 490), new Vector2(320, 490), new Vector2(420, 490), new Vector2(515, 405),
            new Vector2(645, 490), new Vector2(720, 490), new Vector2(810, 490), new Vector2(1010, 490), new Vector2(1095, 490),
            new Vector2(1185, 490), new Vector2(1300, 432), new Vector2(1460, 432), new Vector2(1570, 490), new Vector2(1660, 490),
            new Vector2(1750, 490), new Vector2(1840, 490), new Vector2(1925, 490), new Vector2(2000, 490), new Vector2(2070, 490),
        };

        struct Leg { public Vector2 a, b; public float hop; }
        struct Mark { public Vector2 p; public bool dot; }
        readonly List<Leg> legs = new List<Leg>();
        readonly List<Mark> marks = new List<Mark>();

        Texture2D paper, sketch, roll, slip, slipCurrent, tick, foot, dot, glow, soft;
        readonly Texture2D[] idle = new Texture2D[5], happy = new Texture2D[5], walk = new Texture2D[10];
        GUIStyle softStyle, numberCurrent, numberDone, tagNumber, tagName, tagHint, labelTitle, labelSub, button;

        public int Unlocked { get; private set; } = 1;
        public int Target { get; private set; }
        public float KidX { get; private set; }
        public bool Arrived => Mathf.Abs(KidX - Stands[Target].x) < .01f;
        public bool Loaded => paper && roll && slip && slipCurrent && tick && foot && walk[9] && idle[4];
        public static int StationCount => Stands.Length;

        [Header("Title page transition")]
        /// <summary>Draw the dark pool of light behind the scroll (off when it lies on the title page's desk).</summary>
        public bool Backdrop = true;
        /// <summary>Slips, buttons, labels and the kid answer the mouse (off while the camera is still moving).</summary>
        public bool Interactive = true;
        public bool ShowKid = true;
        /// <summary>While unrolling on the desk: how far the paper is out, and where the view looks.</summary>
        public float? EdgeOverride, ViewOverride;
        public float RollFatOverride = -1f;
        /// <summary>Draw nothing of the scroll (the title page shows it rolled up, seen at eye level, instead).</summary>
        public bool HideScroll;

        /// <summary>Where the paper ends while rolled up: just a lip showing under the roll.</summary>
        public static float ClosedEdge => BoxX + 26f;
        /// <summary>Where the roll stood while station i (0-based) was the newest open one.</summary>
        public static float EdgeWhenNewest(int i) => Edges[Mathf.Clamp(i, 0, Edges.Length - 1)];
        public float OpenEdge => Mathf.Min(Edges[Unlocked - 1], BoxX + BoxW);
        /// <summary>The view with the kid at its station (where the level select settles).</summary>
        public float SettledView => ViewFor(Stands[Target].x);
        /// <summary>A view that puts a rolled-up scroll in the middle of the page.</summary>
        public static float ClosedView => ClosedEdge - 800f / KDesk;

        float ViewFor(float kidX)
        {
            // on the desk the view stops at the roll; full page, it may look past it at the sketch still to come
            float minDesk = BoxX - 40f, maxDesk = Mathf.Max(minDesk, Edges[Unlocked - 1] - (PageW - 190f) / K);
            // (but the roll keeps to the right quarter of the page: mostly unrolled painting, a little sketch)
            float minFull = BoxX + 8f, maxFull = Mathf.Min(BoxX + BoxW - 8f - PageW / K, Edges[Unlocked - 1] - .72f * PageW / K);
            float min = Mathf.Lerp(minDesk, minFull, FillPage), max = Mathf.Max(min, Mathf.Lerp(maxDesk, maxFull, FillPage));
            return Mathf.Clamp(kidX - .42f * PageW / K, min, max);
        }

        int facing = 1;
        float view, viewVelocity, anim, happyUntil, speed = WalkSpeed;
        bool viewSet, walking;

        public void LoadArt()
        {
            if (paper) return;
            paper = Resources.Load<Texture2D>("Scroll/paper");
            sketch = Resources.Load<Texture2D>("Scroll/paper_sketch");
            roll = Resources.Load<Texture2D>("Scroll/roll");
            slip = Resources.Load<Texture2D>("Scroll/slip");
            slipCurrent = Resources.Load<Texture2D>("Scroll/slip_current");
            tick = Resources.Load<Texture2D>("Scroll/tick");
            foot = Resources.Load<Texture2D>("Scroll/footprint");
            dot = Resources.Load<Texture2D>("Scroll/hop_dot");
            for (int i = 0; i < 5; i++)
            {
                idle[i] = Resources.Load<Texture2D>($"Scroll/kid_idle_{i + 1:00}");
                happy[i] = Resources.Load<Texture2D>($"Scroll/kid_idle_{i + 1:00}_happy");
            }
            for (int i = 0; i < 10; i++) walk[i] = Resources.Load<Texture2D>($"Scroll/kid_walk_{i + 1:00}");
            glow = MakeGlow();
            soft = MakeSoft();
            BuildRoute();
        }

        /// <summary>Open the page with stations 1..unlocked showing and the kid at station `at` (0-based).</summary>
        public void Open(int unlocked, int at)
        {
            Unlocked = Mathf.Clamp(unlocked, 1, Stands.Length);
            Target = Mathf.Clamp(at, 0, Unlocked - 1);
            KidX = Stands[Target].x;
            viewSet = false;
            walking = false;
        }

        /// <summary>A / D pressed: walk to the next station that way (a second press while walking goes one further).</summary>
        public void Step(int dir)
        {
            float gap = Stands[Target].x - KidX;
            if (!Arrived && (gap > 0) == (dir > 0)) { SetTarget(Target + dir); return; }
            if (dir > 0)
            {
                for (int i = 0; i < Unlocked; i++)
                    if (Stands[i].x > KidX + .5f) { SetTarget(i); return; }
            }
            else
            {
                for (int i = Unlocked - 1; i >= 0; i--)
                    if (Stands[i].x < KidX - .5f) { SetTarget(i); return; }
            }
        }

        public void WalkTo(int station) => SetTarget(station);

        void SetTarget(int station)
        {
            Target = Mathf.Clamp(station, 0, Unlocked - 1);
            // a long walk (a click on a far slip) goes faster, so it never takes more than about two seconds
            speed = Mathf.Max(WalkSpeed, Mathf.Abs(Stands[Target].x - KidX) / 2.2f);
        }

        /// <summary>Move the kid and the view. `held` is the direction key held down (-1, 0, 1): it keeps the kid walking.</summary>
        public void Tick(float dt, int held)
        {
            if (held != 0 && Arrived) Step(held);
            float gap = Stands[Target].x - KidX;
            walking = Mathf.Abs(gap) > .01f;
            if (walking)
            {
                KidX += Mathf.Sign(gap) * Mathf.Min(Mathf.Abs(gap), speed * dt);
                facing = gap > 0 ? 1 : -1;
                anim += dt * Mathf.Min(speed / 9f, 16f);
                if (Arrived) { happyUntil = Time.unscaledTime + .7f; anim = 0f; }
            }
            else anim += dt * 6f;

            float want = ViewFor(KidX);
            if (!viewSet) { view = want; viewVelocity = 0f; viewSet = true; }
            view = Mathf.SmoothDamp(view, want, ref viewVelocity, .35f, Mathf.Infinity, Mathf.Max(dt, 1e-4f));
        }

        // ---------------------------------------------------------------- route

        void BuildRoute()
        {
            legs.Clear();
            marks.Clear();
            for (int i = 1; i < Stands.Length; i++)
            {
                Vector2 p0 = Stands[i - 1], p1 = Stands[i];
                if (Mathf.Abs(p0.y - p1.y) < 2 && p0.y == Floor)
                {
                    AddWalk(p0, p1);
                    Prints(new Vector2(p0.x + 10, p0.y + 2), new Vector2(p1.x - 10, p1.y + 2));
                    continue;
                }
                float x0 = p0.x;
                if (p0.y != Floor)
                {
                    AddHop(p0, new Vector2(x0 + 50, Floor), 20);
                    Dots(new Vector2(x0 + 12, p0.y), new Vector2(x0 + 50, Floor + 2), 20);
                    x0 += 50;
                }
                if (p1.y != Floor)
                {
                    AddWalk(new Vector2(x0, Floor), new Vector2(p1.x - 55, Floor));
                    AddHop(new Vector2(p1.x - 55, Floor), p1, 26);
                    Prints(new Vector2(x0 + 10, Floor + 2), new Vector2(p1.x - 55, Floor + 2));
                    Dots(new Vector2(p1.x - 45, Floor + 2), new Vector2(p1.x - 10, p1.y), 26);
                }
                else
                {
                    AddWalk(new Vector2(x0, Floor), p1);
                    Prints(new Vector2(x0 + 10, Floor + 2), new Vector2(p1.x - 10, p1.y + 2));
                }
            }
        }

        void AddWalk(Vector2 a, Vector2 b) { if (b.x > a.x) legs.Add(new Leg { a = a, b = b }); }
        void AddHop(Vector2 a, Vector2 b, float height) => legs.Add(new Leg { a = a, b = b, hop = height });

        void Prints(Vector2 a, Vector2 b)
        {
            int n = Mathf.Max(1, (int)(Vector2.Distance(a, b) / 12f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n);
                p.y += (i % 2 == 1 ? 4f : -4f) / 2.4f;
                marks.Add(new Mark { p = p });
            }
        }

        void Dots(Vector2 a, Vector2 b, float height)
        {
            for (int i = 1; i < 9; i++)
            {
                float t = i / 9f;
                var p = Vector2.Lerp(a, b, t);
                p.y -= 4f * height * t * (1f - t);
                marks.Add(new Mark { p = p, dot = true });
            }
        }

        /// <summary>Feet height on the route at strip x, and whether that bit is a hop.</summary>
        float FeetAt(float x, out bool hopping)
        {
            hopping = false;
            foreach (var leg in legs)
            {
                if (x < leg.a.x - .01f || x > leg.b.x + .01f) continue;
                float t = Mathf.InverseLerp(leg.a.x, leg.b.x, x);
                hopping = leg.hop > 0 && t > .02f && t < .98f;
                return Mathf.Lerp(leg.a.y, leg.b.y, t) - 4f * leg.hop * t * (1f - t);
            }
            return x <= Stands[0].x ? Stands[0].y : Floor;
        }

        // ---------------------------------------------------------------- drawing

        Vector2 S(float sx, float sy) => new Vector2(K * (sx - view), Top + K * (sy - BoxY));

        /// <summary>The middle of station i's slip on the page (for the auto-demo's pointer).</summary>
        public Vector2 SlipCentre(int i) => S(Slips[i].x, Slips[i].y);

        /// <summary>Draw the page inside the 1600 x 900 group. Returns the room to play, or -1.</summary>
        public int Draw(bool[] cleared, string[] names, string[] hints)
        {
            if (!Loaded) return -1;
            float liveView = view;
            if (ViewOverride.HasValue) view = ViewOverride.Value;
            int result = DrawPage(cleared, names, hints);
            view = liveView;
            return result;
        }

        int DrawPage(bool[] cleared, string[] names, string[] hints)
        {
            EnsureStyles();
            int play = -1;
            // the same pointer the game cursor follows (the auto-demo's bot pointer included)
            Vector2 pointer = GameInput.MousePosition;
            Vector2 mouse = GUIUtility.ScreenToGUIPoint(new Vector2(pointer.x, Screen.height - pointer.y));

            // a soft pool of light where the scroll lies
            if (Backdrop) Tint(glow, new Rect(60, -40, 1480, 1000), new Color(.24f, .31f, .26f, .55f));
            if (HideScroll) return -1;

            float edge = Mathf.Min(EdgeOverride ?? Edges[Unlocked - 1], BoxX + BoxW);
            float sx0 = Mathf.Max(BoxX, view - 2f);
            Vector2 p0 = S(sx0, BoxY);
            float pw = K * (edge - sx0), ph = K * BoxH;
            if (FillPage < 1f) Soft(new Rect(p0.x - 12, p0.y - 6, pw + 40, ph + 40), new Color(0, 0, 0, .6f * (1f - FillPage)));
            GUI.DrawTextureWithTexCoords(new Rect(p0.x, p0.y, pw, ph), paper,
                new Rect((sx0 - BoxX) / BoxW, 0, (edge - sx0) / BoxW, 1));
            // full page: the rooms not reached yet show past the roll as a faint pencil sketch
            float viewEnd = Mathf.Min(view + PageW / K + 2f, BoxX + BoxW);
            if (FillPage > 0f && sketch && edge < viewEnd)
            {
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, FillPage);
                GUI.DrawTextureWithTexCoords(new Rect(S(edge, BoxY).x, p0.y, K * (viewEnd - edge), ph), sketch,
                    new Rect((edge - BoxX) / BoxW, 0, (viewEnd - edge) / BoxW, 1));
                GUI.color = old;
            }

            // the footprints and hop dots up to the newest open station
            float lastX = Stands[Unlocked - 1].x;
            float fw = 19f * K / 2.4f, dw = 8f * K / 2.4f;
            foreach (var m in marks)
            {
                if (m.p.x > lastX + 1 || m.p.x > edge - 14) continue;
                var c = S(m.p.x, m.p.y);
                var tex = m.dot ? dot : foot;
                float w = m.dot ? dw : fw, h = w * tex.height / tex.width;
                Tint(tex, new Rect(c.x - w / 2, c.y - h / 2, w, h), new Color(1, 1, 1, m.dot ? .7f : .62f));
            }

            // the roll, with warm light leaking from under it (home is in there)
            if (edge < BoxX + BoxW)
            {
                float ex = S(edge, BoxY).x;
                Tint(glow, Rect.MinMaxRect(ex - 170, p0.y + ph * .32f, ex + 60, p0.y + ph * 1.16f), new Color(1f, .77f, .44f, .75f));
                float fat = (RollFatOverride > 0f ? RollFatOverride : 1.25f - .45f * Unlocked / 15f) * Mathf.Lerp(1f, .5f, FillPage);
                float rh = ph * 1.06f, rw = roll.width * rh / roll.height * 1.25f * fat;
                float rx = ex - rw * .35f, ry = p0.y + (ph - rh) / 2;
                Soft(new Rect(rx - 6, ry - 2, rw + 32, rh + 28), new Color(0, 0, 0, .65f));
                GUI.DrawTexture(new Rect(rx, ry, rw, rh), roll);
                if (Interactive)   // the warm seam of light under the roll (home is in there); not on the rolled-up scroll
                    Line(new Vector2(rx + rw * .16f, ry + rh * .62f), new Vector2(rx + rw * .12f, ry + rh * .95f), 4f, new Color(1f, .84f, .55f, .55f));
            }

            // the station slips; the newest room glows
            int newest = Unlocked - 1;
            bool newestOpen = !cleared[newest];
            if (newestOpen && Interactive)
            {
                var c = SlipCentre(newest);
                Tint(glow, new Rect(c.x - 95, c.y - 95, 190, 190), new Color(1f, .8f, .47f, .55f));
            }
            int hovered = -1;
            for (int i = 0; i < Unlocked; i++)
            {
                if (Slips[i].x > edge - 18) continue;   // still rolled up
                var c = SlipCentre(i);
                float hs = 44f * K / KDesk;
                var hit = new Rect(c.x - hs, c.y - hs, hs * 2, hs * 2);
                bool over = Interactive && hit.Contains(mouse);
                if (over) hovered = i;
                bool current = i == newest && newestOpen;
                DrawSlip(c, Slips[i].z, i + 1, current, cleared[i], over || (i == Target && Arrived));
                if (Interactive && GameCursor.Button(hit))
                {
                    if (i == Target && Arrived) play = i;
                    else WalkTo(i);
                }
            }

            if (ShowKid) DrawKid();
            if (!Interactive) return -1;

            // the slip's tag: the hovered one, else the one the kid stands at (click the slip to play)
            int tagged = hovered >= 0 ? hovered : Arrived ? Target : -1;
            if (tagged >= 0)
            {
                var c = SlipCentre(tagged);
                float sc = K / KDesk;
                string sub = (cleared[tagged] ? "Cleared" : "New room") + " · " +
                             (tagged == Target && Arrived ? "click to play" : "click to walk here");
                Label(new Vector2(c.x + 46 * sc, c.y - 52 * sc), $"{tagged + 1:00}  {Name(names, tagged)}", sub, 92 * sc);
            }
            return play;
        }

        static string Name(string[] names, int i) => names != null && i < names.Length ? names[i] : $"Room {i + 1:00}";

        void DrawSlip(Vector2 c, float tilt, int number, bool current, bool done, bool lifted)
        {
            float s = K / 2.4f;
            var tex = current ? slipCurrent : slip;
            float w = (current ? 92 : 78) * s, h = w * tex.height / tex.width;
            if (lifted) c.y -= 8;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(-tilt, c);
            Vector2 off = lifted ? new Vector2(6, 11) : new Vector2(3, 4);
            Tint(tex, new Rect(c.x - w / 2 + off.x - 2, c.y - h / 2 + off.y - 2, w + 4, h + 4),
                new Color(.12f, .08f, .06f, lifted ? .42f : .28f));
            GUI.DrawTexture(new Rect(c.x - w / 2, c.y - h / 2, w, h), tex);
            var numberRect = new Rect(c.x - w / 2 - (done ? 5 * s : 0), c.y + h * .08f - h * .3f, w, h * .6f);
            GUI.Label(numberRect, number.ToString("00"), current ? numberCurrent : numberDone);
            if (done)
            {
                float tw = 34 * s, th = tw * tick.height / tick.width;
                GUI.DrawTexture(new Rect(c.x + w / 2 - 26 * s, c.y - h / 2 + 4 * s, tw, th), tick);
            }
            GUI.matrix = matrix;
        }

        void DrawKid()
        {
            float feet = FeetAt(KidX, out bool hopping);
            Vector2 p = S(KidX, feet);
            Texture2D tex;
            if (hopping) tex = walk[2];
            else if (walking) tex = walk[(int)anim % walk.Length];
            else tex = (Time.unscaledTime < happyUntil ? happy : idle)[(int)anim % idle.Length];
            float k = K * KidHeight / FrameH;
            var r = new Rect(p.x - FeetX * k, p.y - FeetY * k, FrameW * k, FrameTall * k);
            if (facing >= 0) GUI.DrawTexture(r, tex);
            else GUI.DrawTextureWithTexCoords(r, tex, new Rect(1, 0, -1, 1));
        }

        void Label(Vector2 at, string title, string sub, float flip = 92f)
        {
            float w = Mathf.Max(labelTitle.CalcSize(new GUIContent(title)).x, labelSub.CalcSize(new GUIContent(sub)).x) + 30;
            const float h = 76;
            if (at.x + w > PageW - 20) at.x -= w + flip;
            at.y = Mathf.Max(at.y, 84);
            var r = new Rect(at.x, at.y, w, h);
            Soft(new Rect(r.x - 10, r.y - 4, r.width + 30, r.height + 26), new Color(0, 0, 0, .35f));
            Fill(r, new Color32(120, 96, 72, 255));
            Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), new Color(.98f, .953f, .886f, .97f));
            GUI.Label(new Rect(r.x + 15, r.y + 6, w, 36), title, labelTitle);
            GUI.Label(new Rect(r.x + 15, r.y + 42, w, 26), sub, labelSub);
        }

        // ---------------------------------------------------------------- helpers

        static void Tint(Texture tex, Rect r, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, tex);
            GUI.color = old;
        }

        static void Fill(Rect r, Color color) => Tint(Texture2D.whiteTexture, r, color);

        void Soft(Rect r, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            // nine-sliced by hand: GUIStyle.Draw can repeat the last label's text
            var tex = softStyle.normal.background;
            float b = softStyle.border.left, n = tex.width;
            float[] xs = { r.x, r.x + Mathf.Min(b, r.width / 2), r.xMax - Mathf.Min(b, r.width / 2), r.xMax };
            float[] ys = { r.y, r.y + Mathf.Min(b, r.height / 2), r.yMax - Mathf.Min(b, r.height / 2), r.yMax };
            float[] us = { 0f, b / n, 1f - b / n, 1f };
            var old = GUI.color;
            GUI.color = color;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    var dst = Rect.MinMaxRect(xs[i], ys[j], xs[i + 1], ys[j + 1]);
                    if (dst.width > 0 && dst.height > 0)
                        GUI.DrawTextureWithTexCoords(dst, tex, Rect.MinMaxRect(us[i], 1f - us[j + 1], us[i + 1], 1f - us[j]));
                }
            GUI.color = old;
        }

        static void Line(Vector2 a, Vector2 b, float weight, Color color)
        {
            var matrix = GUI.matrix;
            var d = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - weight * .5f, d.magnitude, weight), color);
            GUI.matrix = matrix;
        }

        static void Arrow(float x, float y, float size, Color color)
        {
            Line(new Vector2(x - size, y), new Vector2(x + size, y), 2, color);
            Line(new Vector2(x + size, y), new Vector2(x + size * .35f, y - size * .65f), 2, color);
            Line(new Vector2(x + size, y), new Vector2(x + size * .35f, y + size * .65f), 2, color);
        }

        static Texture2D MakeGlow()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + .5f) / n * 2 - 1, dy = (y + .5f) / n * 2 - 1;
                    float a = Mathf.Exp(-4.5f * (dx * dx + dy * dy)) * Mathf.Clamp01(1.2f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(a)));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>A white square with soft edges, drawn nine-sliced as a blurred drop shadow.</summary>
        Texture2D MakeSoft()
        {
            const int n = 64, b = 28;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = Mathf.SmoothStep(0, 1, Mathf.Min(x, n - 1 - x) / (float)b);
                    float fy = Mathf.SmoothStep(0, 1, Mathf.Min(y, n - 1 - y) / (float)b);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * fx * fy));
                }
            t.SetPixels32(px);
            t.Apply();
            softStyle = new GUIStyle { border = new RectOffset(b, b, b, b) };
            softStyle.normal.background = t;
            return t;
        }

        void EnsureStyles()
        {
            if (tagName != null) return;
            var serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 40);
            var sans = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 24);
            var hand = Font.CreateDynamicFontFromOSFont(new[] { "Segoe Print", "Segoe Script", "Georgia" }, 28);
            numberCurrent = Style(hand, 28, new Color32(62, 46, 36, 255), FontStyle.Bold, TextAnchor.MiddleCenter);
            numberDone = Style(hand, 23, new Color32(112, 94, 78, 255), FontStyle.Bold, TextAnchor.MiddleCenter);
            tagNumber = Style(serif, 36, new Color32(214, 172, 102, 255));
            tagName = Style(serif, 40, new Color32(242, 233, 212, 255), FontStyle.Italic);
            tagHint = Style(serif, 22, new Color32(214, 204, 182, 255), FontStyle.Italic);
            labelTitle = Style(serif, 26, new Color32(62, 46, 36, 255));
            labelSub = Style(sans, 17, new Color32(120, 100, 82, 255));
            button = Style(sans, 25, new Color32(32, 55, 51, 255));
        }

        static GUIStyle Style(Font face, int size, Color color, FontStyle weight = FontStyle.Normal, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var style = new GUIStyle { font = face, fontSize = size, fontStyle = weight, alignment = anchor };
            style.normal.textColor = color;
            return style;
        }
    }
}
