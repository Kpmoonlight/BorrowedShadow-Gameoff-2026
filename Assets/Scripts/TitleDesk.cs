using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// The title page and its camera (ArtReview/Menus/home_D_desk_flat_*): a desk against the bedroom wall at dusk.
    /// The desk lamp throws a small paper cut-out of the title, and the kid beside it, as one big shadow onto the
    /// wall; the menu is paper notes pinned to the wall; the scroll lies rolled up flat on the desk.
    /// Opening the rooms, the camera moves forward and tips down until it looks straight at the desk, while the
    /// scroll unrolls along it; looking straight down, the desk is the level select's background.
    ///
    /// The desk top is laid out like the level-select page (1600 x 900, seen from above). For a camera angle k
    /// (0 = eye level with the desk, 1 = straight down) <see cref="Homography"/> maps that page onto the screen.
    /// Layout notes from the art review (ChatGPT, 2026-12): the lamp sits fully in frame and points up-right at
    /// the wall; title and kid shadows share one warm grey-plum colour with the wallpaper showing through; the
    /// rolled scroll and the props on the desk stay small so the eye finds the big shadow first; dusk lives in
    /// the cool corners, the lamp's apricot light around the title.
    /// </summary>
    public class TitleDesk
    {
        Texture2D wallpaper, wood, paper, pin, glow, kid, kidSilhouette, lamp, rollFront;
        GUIStyle shadowBig, shadowItalic, standee, standeeItalic, noteText, noteSmall;

        // the desk page's corners on screen at the title (eye level), half way, and (implicitly) straight down
        static readonly Vector2[] Far0 = { new Vector2(0, 640), new Vector2(1600, 640) };
        static readonly Vector2[] Near0 = { new Vector2(1960, 850), new Vector2(-360, 850) };
        static readonly Vector2[] FarMid = { new Vector2(120, 330), new Vector2(1480, 330) };
        static readonly Vector2[] NearMid = { new Vector2(1750, 920), new Vector2(-150, 920) };

        static readonly Color ShadowInk = new Color32(64, 48, 58, 255);
        static readonly Color WoodTint = new Color(.80f, .61f, .44f);

        public void Load()
        {
            if (wallpaper) return;
            wallpaper = Resources.Load<Texture2D>("Title/wallpaper");
            wood = Resources.Load<Texture2D>("Title/wood");
            lamp = Resources.Load<Texture2D>("Title/lamp");
            rollFront = Resources.Load<Texture2D>("Title/roll_front");
            kidSilhouette = Resources.Load<Texture2D>("Title/kid_silhouette");
            paper = Resources.Load<Texture2D>("Hud/paper");
            pin = Resources.Load<Texture2D>("Hud/pin");
            glow = Resources.Load<Texture2D>("Hud/glow");
            kid = Resources.Load<Texture2D>("Scroll/kid_idle_01");
        }

        void EnsureStyles()
        {
            if (shadowBig != null) return;
            var serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 120);
            var hand = Font.CreateDynamicFontFromOSFont(new[] { "Segoe Print", "Segoe Script", "Georgia" }, 40);
            shadowBig = Style(serif, 128, Color.white, FontStyle.Normal);
            shadowItalic = Style(serif, 138, Color.white, FontStyle.Italic);
            standee = Style(serif, 44, new Color32(244, 234, 210, 255), FontStyle.Normal);
            standeeItalic = Style(serif, 48, new Color32(244, 234, 210, 255), FontStyle.Italic);
            noteText = Style(hand, 34, new Color32(62, 46, 36, 255), FontStyle.Normal, TextAnchor.MiddleCenter);
            noteSmall = Style(serif, 18, new Color32(150, 112, 62, 255), FontStyle.Italic, TextAnchor.MiddleCenter);
        }

        static GUIStyle Style(Font f, int size, Color c, FontStyle w, TextAnchor a = TextAnchor.UpperLeft)
        {
            var s = new GUIStyle { font = f, fontSize = size, fontStyle = w, alignment = a, clipping = TextClipping.Overflow };
            s.normal.textColor = c;
            return s;
        }

        // ---------------------------------------------------------------- the camera

        /// <summary>The desk page's four corners (top-left, top-right, bottom-right, bottom-left) on the screen.</summary>
        public static Vector2[] Corners(float k)
        {
            var id = new[] { new Vector2(0, 0), new Vector2(1600, 0), new Vector2(1600, 900), new Vector2(0, 900) };
            var title = new[] { Far0[0], Far0[1], Near0[0], Near0[1] };
            var mid = new[] { FarMid[0], FarMid[1], NearMid[0], NearMid[1] };
            var c = new Vector2[4];
            for (int i = 0; i < 4; i++)
                c[i] = k < .5f ? Vector2.Lerp(title[i], mid[i], k * 2f) : Vector2.Lerp(mid[i], id[i], k * 2f - 1f);
            return c;
        }

        /// <summary>Where the desk meets the wall on the screen.</summary>
        public static float WallFoot(float k) => Corners(k)[0].y;

        /// <summary>The page-to-screen perspective map for camera angle k (a projective matrix).</summary>
        public static Matrix4x4 Homography(float k)
        {
            if (k >= .9999f) return Matrix4x4.identity;
            var src = new[] { new Vector2(0, 0), new Vector2(1600, 0), new Vector2(1600, 900), new Vector2(0, 900) };
            var dst = Corners(k);
            var A = new double[8, 9];
            for (int i = 0; i < 4; i++)
            {
                double x = src[i].x, y = src[i].y, u = dst[i].x, v = dst[i].y;
                double[] r1 = { x, y, 1, 0, 0, 0, -u * x, -u * y, u };
                double[] r2 = { 0, 0, 0, x, y, 1, -v * x, -v * y, v };
                for (int j = 0; j < 9; j++) { A[2 * i, j] = r1[j]; A[2 * i + 1, j] = r2[j]; }
            }
            for (int c = 0; c < 8; c++)
            {
                int p = c;
                for (int r = c + 1; r < 8; r++) if (System.Math.Abs(A[r, c]) > System.Math.Abs(A[p, c])) p = r;
                for (int j = 0; j < 9; j++) { double t = A[c, j]; A[c, j] = A[p, j]; A[p, j] = t; }
                for (int r = 0; r < 8; r++)
                {
                    if (r == c) continue;
                    double f = A[r, c] / A[c, c];
                    for (int j = c; j < 9; j++) A[r, j] -= f * A[c, j];
                }
            }
            var h = new float[8];
            for (int i = 0; i < 8; i++) h[i] = (float)(A[i, 8] / A[i, i]);
            var m = Matrix4x4.identity;
            m.m00 = h[0]; m.m01 = h[1]; m.m02 = 0; m.m03 = h[2];
            m.m10 = h[3]; m.m11 = h[4]; m.m12 = 0; m.m13 = h[5];
            m.m20 = 0; m.m21 = 0; m.m22 = 1; m.m23 = 0;
            m.m30 = h[6]; m.m31 = h[7]; m.m32 = 0; m.m33 = 1;
            return m;
        }

        static Vector2 Project(Matrix4x4 h, Vector2 p)
        {
            Vector4 v = h * new Vector4(p.x, p.y, 0, 1);
            return new Vector2(v.x / v.w, v.y / v.w);
        }

        /// <summary>How big a desk-page unit looks at this point, relative to the title view.</summary>
        static float ScaleAt(float k, Vector2 deskPoint)
        {
            float Size(float kk)
            {
                var h = Homography(kk);
                return Vector2.Distance(Project(h, deskPoint), Project(h, deskPoint + new Vector2(100, 0)));
            }
            return Size(k) / Mathf.Max(1e-3f, Size(0f));
        }

        RenderTexture flat;
        Material quad;

        /// <summary>
        /// Draw the desk page flat (top-down) into a texture, then lay that onto the screen in perspective for camera
        /// angle k (IMGUI ignores the perspective part of GUI.matrix). Repaint only: nothing here answers the mouse.
        /// </summary>
        public void DrawInPerspective(float k, Matrix4x4 page1600, System.Action drawFlat)
        {
            if (Event.current.type != EventType.Repaint) return;
            int w = Screen.width, h = Screen.height;
            if (flat == null || flat.width != w || flat.height != h)
            {
                if (flat != null) flat.Release();
                flat = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { wrapMode = TextureWrapMode.Clamp };
            }
            if (quad == null) quad = new Material(Resources.Load<Shader>("ProjectedQuad"));
            // flat wood under the quad, so its slanted sides never show the page behind
            if (wood)
            {
                var old = GUI.color;
                GUI.color = WoodTint * .92f;
                var band = new Rect(-600, WallFoot(k), 2800, 1000);
                GUI.DrawTextureWithTexCoords(band, wood, new Rect(0, 0, band.width / 560f, band.height / 560f));
                GUI.color = old;
            }
            var prev = RenderTexture.active;
            RenderTexture.active = flat;
            GL.Clear(true, true, new Color(0, 0, 0, 0));
            var m = GUI.matrix;
            GUI.matrix = page1600;
            drawFlat();
            GUI.matrix = m;
            RenderTexture.active = prev;

            var c = Corners(k);
            var page = new[] { new Vector2(0, 0), new Vector2(1600, 0), new Vector2(1600, 900), new Vector2(0, 900) };
            var scr = new Vector2[4];
            var uv = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                Vector3 sp = page1600.MultiplyPoint3x4(new Vector3(c[i].x, c[i].y, 0));
                scr[i] = new Vector2(sp.x, sp.y);
                Vector3 tp = page1600.MultiplyPoint3x4(new Vector3(page[i].x, page[i].y, 0));
                uv[i] = new Vector2(tp.x / w, 1f - tp.y / h);
            }
            Vector2 x = Cross(scr[0], scr[2], scr[1], scr[3]);
            var d = new float[4];
            for (int i = 0; i < 4; i++) d[i] = Vector2.Distance(scr[i], x);
            quad.mainTexture = flat;
            quad.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, w, h, 0);
            GL.Begin(GL.QUADS);
            GL.Color(Color.white);
            for (int i = 0; i < 4; i++)
            {
                float q = d[(i + 2) % 4] > 1e-3f ? (d[i] + d[(i + 2) % 4]) / d[(i + 2) % 4] : 1f;
                GL.TexCoord3(uv[i].x * q, uv[i].y * q, q);
                GL.Vertex3(scr[i].x, scr[i].y, 0);
            }
            GL.End();
            GL.PopMatrix();
        }

        static Vector2 Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            Vector2 r = b - a, s = d - c;
            float den = r.x * s.y - r.y * s.x;
            if (Mathf.Abs(den) < 1e-6f) return (a + b) / 2;
            float t = ((c.x - a.x) * s.y - (c.y - a.y) * s.x) / den;
            return a + r * t;
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>The desk top, in desk-page coordinates: honey-brown boards, the lamp's warm pool on the left.</summary>
        public void DrawDeskTop()
        {
            Load();
            if (!wood) return;
            var r = new Rect(-1400, 0, 4400, 1150);
            var old = GUI.color;
            GUI.color = WoodTint;
            GUI.DrawTextureWithTexCoords(r, wood, new Rect(0, 0, r.width / 560f, r.height / 560f));
            // the lamp's light on the desk; it keeps falling on the scroll's left end while the camera tips down
            GUI.color = new Color(1f, .80f, .54f, .42f);
            GUI.DrawTexture(new Rect(-800, -450, 2000, 1400), glow);
            GUI.color = new Color(1f, .86f, .62f, .30f);
            GUI.DrawTexture(new Rect(300, 0, 800, 700), glow);
            // dusk at the far right end of the desk
            GUI.color = new Color(.06f, .08f, .12f, .40f);
            GUI.DrawTexture(new Rect(1000, -300, 2000, 1600), glow);
            // a thin line where the desk meets the wall
            GUI.color = new Color(.12f, .08f, .05f, .30f);
            GUI.DrawTexture(new Rect(-1400, 0, 4400, 5), Texture2D.whiteTexture);
            GUI.color = old;
        }

        static Rect LampRect(float foot) => new Rect(42, foot + 34 - 320, 226, 320);

        /// <summary>The lamp's mouth (where the light comes from) on the menu page, for a given wall foot.</summary>
        public static Vector2 LampMouth(float foot)
        {
            var r = LampRect(foot);
            return new Vector2(r.x + r.width * .84f, r.y + r.height * .07f);
        }

        /// <summary>
        /// The wall above the desk (it slides up and out of view as the camera tips down), the lamp, and the title's
        /// shadow. Returns how far the wall has moved from the title view.
        /// </summary>
        public float DrawWall(float k, float time, bool realWall = false)
        {
            Load();
            EnsureStyles();
            float foot = WallFoot(k);
            float dy = foot - 640f;
            if (foot <= 0f || !wallpaper) return dy;
            var old = GUI.color;
            Rect lampR = LampRect(foot);
            Vector2 mouth = LampMouth(foot);
            if (realWall)
            {
                // the wall, its light and the shadows are rendered by TitleStage; only the contact shade and the lamp here
                GUI.color = new Color(.1f, .06f, .04f, .22f);
                GUI.DrawTexture(new Rect(-400, foot - 6, 2400, 6), Texture2D.whiteTexture);
                DrawLamp(lampR, mouth);
                GUI.color = old;
                return dy;
            }

            // the wallpaper in low, grey-sage light
            var r = new Rect(-400, foot - 1100, 2400, 1100);
            GUI.color = new Color(.78f, .82f, .78f);
            GUI.DrawTextureWithTexCoords(r, wallpaper, new Rect(0, 0, r.width / 360f, r.height / 360f));
            // calm the pattern behind the title and behind the menu
            GUI.color = new Color(.80f, .80f, .74f, .40f);
            GUI.DrawTexture(new Rect(180, 0 + dy, 1050, 460), glow);
            GUI.DrawTexture(new Rect(1120, 70 + dy, 440, 480), glow);
            // dusk in the corners
            GUI.color = new Color(.07f, .09f, .13f, .50f);
            GUI.DrawTexture(new Rect(1050, foot - 1150, 1300, 1100), glow);
            GUI.DrawTexture(new Rect(-500, foot - 1350, 1300, 800), glow);
            // the lamp's apricot light, a wide soft fan from its mouth up to the right, strongest round the title
            GUI.color = new Color(1f, .80f, .56f, .45f);
            GUI.DrawTexture(new Rect(mouth.x - 260, mouth.y - 560, 1250, 900), glow);
            GUI.color = new Color(1f, .86f, .64f, .35f);
            GUI.DrawTexture(new Rect(mouth.x - 60, mouth.y - 360, 760, 560), glow);
            // contact shade along the desk's back edge
            GUI.color = new Color(.1f, .06f, .04f, .22f);
            GUI.DrawTexture(new Rect(-400, foot - 6, 2400, 6), Texture2D.whiteTexture);

            // the title's shadow and the kid's: one warm grey-plum, the wallpaper showing through, a 1 px soft edge
            float a = Mathf.Clamp01(1f - k * 2.5f);
            if (a > 0f)
            {
                var m = GUI.matrix;
                var shear = Matrix4x4.identity;          // a slight lean, as from a lamp low on the left
                shear.m01 = -.14f;
                shear.m03 = .14f * (dy + 380f);
                GUI.matrix = m * shear;
                for (int i = 0; i < 5; i++)
                {
                    Vector2 o = i == 0 ? Vector2.zero : new Vector2((i % 2 == 0 ? 1 : -1) * 1.2f, (i < 3 ? 1 : -1) * 1.2f);
                    GUI.color = new Color(ShadowInk.r, ShadowInk.g, ShadowInk.b, (i == 0 ? .74f : .10f) * a);
                    GUI.Label(new Rect(300 + o.x, 58 + dy + o.y, 900, 160), "Borrowed", shadowBig);
                    GUI.Label(new Rect(360 + o.x, 192 + dy + o.y, 900, 170), "Shadow", shadowItalic);
                    if (kidSilhouette) GUI.DrawTexture(new Rect(930 + o.x, 70 + dy + o.y, 290, 320), kidSilhouette);
                }
                GUI.matrix = m;
            }

            DrawLamp(lampR, mouth);
            GUI.color = old;
            return dy;
        }

        /// <summary>No lamp is drawn: the light comes from off the left of the desk (the lamp art did not work).</summary>
        public static bool ShowLamp = false;

        void DrawLamp(Rect lampR, Vector2 mouth)
        {
            if (!lamp || !ShowLamp) return;
            GUI.color = new Color(.1f, .07f, .05f, .30f);
            GUI.DrawTexture(new Rect(lampR.x + 8, lampR.yMax - 30, 150, 30), glow);
            GUI.color = Color.white;
            GUI.DrawTexture(lampR, lamp);
            GUI.color = new Color(1f, .93f, .74f, .85f);
            GUI.DrawTexture(new Rect(mouth.x - 40, mouth.y - 40, 80, 80), glow);
        }

        /// <summary>The paper cut-out of the title, the kid and a pencil, standing on the desk (in its perspective).</summary>
        public void DrawOnDesk(float k)
        {
            EnsureStyles();
            float a = Mathf.Clamp01(1f - k * 4f);
            if (a <= 0f) return;
            var h = Homography(k);
            var old = GUI.color;

            // a short, used pencil lying behind the cut-out, pointing at it
            Vector2 p0 = Project(h, new Vector2(300, 330)), p1 = Project(h, new Vector2(352, 312));
            float ps = ScaleAt(k, new Vector2(326, 320));
            Line(p0, p1, 7f * ps, new Color(.80f, .60f, .22f, a));
            Line(p1, p1 + (p1 - p0).normalized * 9f * ps, 4f * ps, new Color(.86f, .74f, .55f, a));
            Line(p0 - (p1 - p0).normalized * 6f * ps, p0, 7f * ps, new Color(.72f, .42f, .40f, a));

            // the cut-out: cream card letters with a thin brown edge, slotted into a low wooden foot
            Vector2 foot = Project(h, new Vector2(470, 560));
            float s = ScaleAt(k, new Vector2(470, 560));
            float x = foot.x - 105 * s, y = foot.y - 104 * s;
            GUI.color = new Color(.1f, .07f, .05f, .30f * a);
            GUI.DrawTexture(new Rect(foot.x - 80 * s, foot.y - 10 * s, 170 * s, 20 * s), glow);
            var m = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(s, s), new Vector2(x, y));
            GUI.color = new Color(.38f, .27f, .2f, a);
            foreach (var o in new[] { new Vector2(-1.5f, 0), new Vector2(1.5f, 0), new Vector2(0, -1.5f), new Vector2(0, 1.5f) })
            {
                GUI.Label(new Rect(x + o.x, y + o.y, 400, 60), "Borrowed", standee);
                GUI.Label(new Rect(x + 28 + o.x, y + 46 + o.y, 400, 60), "Shadow", standeeItalic);
            }
            GUI.color = new Color(1, 1, 1, a);
            GUI.Label(new Rect(x, y, 400, 60), "Borrowed", standee);
            GUI.Label(new Rect(x + 28, y + 46, 400, 60), "Shadow", standeeItalic);
            // the foot: a small block of wood, about two thirds of the lower word
            GUI.color = new Color(.33f, .22f, .14f, a);
            GUI.DrawTexture(new Rect(x + 58, y + 100, 118, 12), Texture2D.whiteTexture);
            GUI.color = new Color(.62f, .44f, .27f, a);
            GUI.DrawTexture(new Rect(x + 60, y + 101, 114, 6), Texture2D.whiteTexture);
            GUI.matrix = m;

            // the rolled-up scroll seen at eye level: its spiral end faces us, a tongue of paper lies to the left.
            // As the camera tips down it gives way to the scroll seen from above (drawn by ScrollMap).
            float ra = Mathf.Clamp01(1f - (k - .10f) / .16f);
            if (rollFront && ra > 0f)
            {
                Vector2 rb = Project(h, new Vector2(840, 727));
                float rs = 190f * ScaleAt(k, new Vector2(840, 727));
                float rh = rs * rollFront.height / rollFront.width;
                GUI.color = new Color(.1f, .07f, .05f, .30f * ra);
                GUI.DrawTexture(new Rect(rb.x - rs * .55f, rb.y - rh * .08f, rs * 1.1f, rh * .16f), glow);
                GUI.color = new Color(1, 1, 1, ra);
                GUI.DrawTexture(new Rect(rb.x - rs / 2, rb.y - rh * .97f, rs, rh), rollFront);
            }

            // the kid, small beside it
            if (kid)
            {
                Vector2 kf = Project(h, new Vector2(612, 572));
                float kh = 140f * ScaleAt(k, new Vector2(612, 572));
                GUI.color = new Color(.1f, .07f, .05f, .32f * a);
                GUI.DrawTexture(new Rect(kf.x - kh * .3f, kf.y - kh * .06f, kh * .6f, kh * .12f), glow);
                GUI.color = new Color(1, 1, 1, a);
                GUI.DrawTexture(new Rect(kf.x - kh * 150f / 260f, kf.y - kh * 312f / 260f, kh * 300f / 260f, kh * 330f / 260f), kid);
            }
            GUI.color = old;
        }

        /// <summary>A paper note pinned to the wall with a handwritten word: the title page's menu items.</summary>
        public bool Note(Rect r, string text, string sub, bool selected, float angle, bool hover)
        {
            EnsureStyles();
            if (hover) r.y -= 4;
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, r.center);
            var old = GUI.color;
            GUI.color = new Color(.12f, .08f, .05f, hover ? .34f : .24f);
            GUI.DrawTexture(new Rect(r.x + 2, r.y + (hover ? 5 : 3), r.width, r.height), paper);
            GUI.color = selected ? new Color(1f, .93f, .76f) : Color.white;
            GUI.DrawTexture(r, paper);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(r.center.x - 13, r.y - 9, 26, 26), pin);
            GUI.color = old;
            if (string.IsNullOrEmpty(sub)) GUI.Label(r, text, noteText);
            else
            {
                GUI.Label(new Rect(r.x, r.y + 6, r.width, r.height - 30), text, noteText);
                GUI.Label(new Rect(r.x, r.yMax - 34, r.width, 24), sub, noteSmall);
            }
            GUI.matrix = m;
            GameCursor.MarkHover(r);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Two faint old pin holes: this note has been moved before.</summary>
        public void OldPinHoles(Vector2 at)
        {
            var old = GUI.color;
            GUI.color = new Color(.25f, .2f, .18f, .35f);
            GUI.DrawTexture(new Rect(at.x, at.y, 3, 3), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(at.x + 14, at.y + 5, 3, 3), Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Line(Vector2 a, Vector2 b, float w, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            var m = GUI.matrix;
            var d = b - a;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - w / 2, d.magnitude, w), Texture2D.whiteTexture);
            GUI.matrix = m;
            GUI.color = old;
        }
    }
}
