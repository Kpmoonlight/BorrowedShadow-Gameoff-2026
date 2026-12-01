using System.Collections;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// After the kid has slipped into the goal, the whole room turns over like a page, from the screen corner
    /// nearest the goal (plan: ArtSource/Goal/goal_plan.md). The room is captured once; the turned-over part
    /// shows the paper's back; underneath is the next page:
    ///   Rooms 1-14 - a card for the next room (until the room-select scroll can take this place),
    ///   Room 20    - home (HomeAtDusk) across the whole screen, "Home, at last.".
    /// Enter is offered once the page has settled (<see cref="Ready"/>).
    /// </summary>
    public class PageTurn : MonoBehaviour
    {
        public const float TurnTime = .82f;
        const float SettleTime = .25f;

        static readonly Color Paper = new Color32(239, 228, 204, 255);
        static readonly Color PaperBack = new Color32(232, 219, 193, 255);
        static readonly Color Ink = new Color32(62, 46, 36, 255);
        static readonly Color Brass = new Color32(160, 122, 66, 255);

        Texture2D front;
        Material gl;
        Vector2 corner, inward;             // the screen corner the page lifts from, and the turn's direction
        float startDistance, fullDistance;
        float startedAt = -1f;
        bool home;
        /// <summary>The page turns over onto the desk the level-select scroll lies on (no card, no text).</summary>
        public bool toDesk;
        Texture2D wood;
        string nextNumber, nextName;
        Texture2D homePicture;
        GUIStyle title, label, hint, homeTitle;

        /// <summary>True from the moment the page lies still and the next step can be taken.</summary>
        public bool Ready => startedAt >= 0f && Time.time - startedAt > TurnTime + SettleTime;

        /// <summary>Start turning the page. goalScreen: the goal's position in screen pixels (origin bottom left).</summary>
        public void Begin(Vector2 goalScreen, bool toHome, string number, string name)
        {
            home = toHome;
            nextNumber = number;
            nextName = name;
            var shader = Resources.Load<Shader>("PageTurnGL");
            gl = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            homePicture = Resources.Load<Texture2D>("HomeAtDusk");
            wood = Resources.Load<Texture2D>("Title/wood");

            var size = new Vector2(Screen.width, Screen.height);
            corner = new Vector2(goalScreen.x > size.x * .5f ? size.x : 0f, goalScreen.y > size.y * .5f ? size.y : 0f);
            inward = (size - 2f * corner).normalized;     // toward the opposite corner
            fullDistance = Vector2.Dot(size - 2f * corner, inward) * 1.02f;
            startDistance = Mathf.Clamp(Vector2.Dot(goalScreen - corner, inward) * .8f, 0f, fullDistance * .5f);
            StartCoroutine(Capture());
        }

        IEnumerator Capture()
        {
            yield return new WaitForEndOfFrame();
            front = ScreenCapture.CaptureScreenshotAsTexture();
            startedAt = Time.time;
        }

        void OnDestroy()
        {
            if (front) Destroy(front);
            if (gl) Destroy(gl);
        }

        void EnsureStyles()
        {
            if (title != null) return;
            var serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 64);
            var sans = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 20);
            title = new GUIStyle { font = serif, alignment = TextAnchor.MiddleCenter, richText = false };
            title.normal.textColor = Ink;
            label = new GUIStyle { font = sans, alignment = TextAnchor.MiddleCenter };
            label.normal.textColor = Brass;
            hint = new GUIStyle(label);
            hint.normal.textColor = new Color(Ink.r, Ink.g, Ink.b, .75f);
            homeTitle = new GUIStyle(title);
            homeTitle.normal.textColor = new Color32(255, 241, 214, 255);
        }

        void OnGUI()
        {
            GUI.depth = -900; // over the room's HUD, under the cursor
            if (startedAt < 0f || front == null || Event.current.type != EventType.Repaint) return;
            EnsureStyles();
            float s = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            title.fontSize = Mathf.RoundToInt(62 * s);
            homeTitle.fontSize = Mathf.RoundToInt(68 * s);
            label.fontSize = hint.fontSize = Mathf.RoundToInt(20 * s);

            float t = Mathf.Clamp01((Time.time - startedAt) / TurnTime);
            // A small lift first (the corner is already open), then the fold sweeps across.
            float e = t < .16f ? .05f * (t / .16f) : .05f + .95f * Mathf.SmoothStep(0f, 1f, (t - .16f) / .84f);
            float d = Mathf.Lerp(startDistance, fullDistance, e);

            DrawUnder();
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            DrawFront(d);
            GL.PopMatrix();
            DrawNextLabels(t);
        }

        // ---- the page underneath ----

        void DrawUnder()
        {
            var all = new Rect(0, 0, Screen.width, Screen.height);
            if (toDesk && wood != null)
            {
                var old = GUI.color;
                GUI.color = new Color(.86f, .74f, .62f);
                float tile = 330f * Screen.height / 900f;
                GUI.DrawTextureWithTexCoords(all, wood, new Rect(0, 0, Screen.width / tile, Screen.height / tile));
                GUI.color = old;
            }
            else if (home && homePicture != null)
            {
                // A 16:9 cut of the 768 x 768 painting: from (0, 320) to (768, 752), wider screens crop more sky.
                float aspect = Screen.width / (float)Screen.height;
                float h = Mathf.Min(1f, (768f / aspect) / 768f);
                float centreV = 1f - (320f + 216f) / 768f;
                var uv = new Rect(0f, Mathf.Clamp(centreV - h * .5f, 0f, 1f - h), 1f, h);
                GUI.DrawTextureWithTexCoords(all, homePicture, uv);
            }
            else
            {
                var old = GUI.color;
                GUI.color = Paper;
                GUI.DrawTexture(all, Texture2D.whiteTexture);
                GUI.color = old;
            }
        }

        void DrawNextLabels(float t)
        {
            // Text on the page underneath: only where the page has turned away, so draw it once it is fully clear.
            if (t < .999f || toDesk) return;
            float s = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            float cy = Screen.height * .5f;
            bool ready = Ready;
            if (home)
            {
                var shade = new GUIStyle(homeTitle);
                shade.normal.textColor = new Color(0f, 0f, 0f, .35f);
                GUI.Label(new Rect(3 * s, cy - 120 * s + 3 * s, Screen.width, 90 * s), "Home, at last.", shade);
                GUI.Label(new Rect(0, cy - 120 * s, Screen.width, 90 * s), "Home, at last.", homeTitle);
                if (ready)
                {
                    var light = new GUIStyle(hint);
                    light.normal.textColor = new Color(1f, .95f, .86f, .9f);
                    GUI.Label(new Rect(0, Screen.height - 90 * s, Screen.width, 40 * s), "Enter  ·  back to the menu        R  ·  play again", light);
                }
                return;
            }
            GUI.Label(new Rect(0, cy - 100 * s, Screen.width, 36 * s), nextNumber, label);
            GUI.Label(new Rect(0, cy - 60 * s, Screen.width, 90 * s), nextName, title);
            var line = new Rect(Screen.width * .5f - 40 * s, cy + 46 * s, 80 * s, Mathf.Max(1f, 2 * s));
            var old = GUI.color;
            GUI.color = Brass;
            GUI.DrawTexture(line, Texture2D.whiteTexture);
            GUI.color = old;
            if (ready) GUI.Label(new Rect(0, cy + 70 * s, Screen.width, 40 * s), "Enter  ·  next room        R  ·  play again", hint);
        }

        // ---- the page that turns ----

        void DrawFront(float d)
        {
            var rect = new[] { new Vector2(0, 0), new Vector2(Screen.width, 0), new Vector2(Screen.width, Screen.height), new Vector2(0, Screen.height) };
            var still = Clip(rect, d, keepBeyond: true);   // the part of the room not yet lifted
            var lifted = Clip(rect, d, keepBeyond: false); // lifted, and laid over onto the far side of the fold

            // the lifted page's shadow on what lies beneath, just ahead of the fold
            gl.mainTexture = Texture2D.whiteTexture;
            gl.SetPass(0);
            Vector2 along = new Vector2(-inward.y, inward.x);
            Vector2 foldPoint = corner + inward * d;
            float diag = new Vector2(Screen.width, Screen.height).magnitude;
            GL.Begin(GL.QUADS);
            float shadowWidth = Mathf.Lerp(18f, 70f, Mathf.Clamp01(d / (fullDistance * .3f)));
            GL.Color(new Color(0f, 0f, 0f, .28f));
            GL.Vertex(foldPoint - along * diag); GL.Vertex(foldPoint + along * diag);
            GL.Color(new Color(0f, 0f, 0f, 0f));
            GL.Vertex(foldPoint + along * diag - inward * shadowWidth); GL.Vertex(foldPoint - along * diag - inward * shadowWidth);
            GL.End();

            // the room, still flat
            gl.mainTexture = front;
            gl.SetPass(0);
            Fan(still, Color.white, true);

            // the turned-over flap: the paper's back, darker at the fold, lit toward its tip
            if (lifted.Length >= 3)
            {
                var flap = new Vector2[lifted.Length];
                for (int i = 0; i < lifted.Length; i++)
                    flap[i] = lifted[i] + 2f * (d - Vector2.Dot(lifted[i] - corner, inward)) * inward;
                // the flap's shadow on the room, cast a little away from the fold
                gl.mainTexture = Texture2D.whiteTexture;
                gl.SetPass(0);
                var cast = new Vector2[flap.Length];
                for (int i = 0; i < flap.Length; i++) cast[i] = flap[i] + inward * 10f + new Vector2(6f, -8f);
                Fan(cast, new Color(0f, 0f, 0f, .18f), false);
                GL.Begin(GL.TRIANGLES);
                for (int i = 1; i < flap.Length - 1; i++)
                {
                    FlapVertex(flap[0], d); FlapVertex(flap[i], d); FlapVertex(flap[i + 1], d);
                }
                GL.End();
            }
        }

        void FlapVertex(Vector2 p, float d)
        {
            float fromFold = Vector2.Dot(p - corner, inward) - d;                 // 0 at the fold, grows toward the tip
            float k = Mathf.Clamp01(fromFold / Mathf.Max(60f, d));
            Color c = Color.Lerp(PaperBack * .78f, PaperBack * 1.04f, Mathf.Sqrt(k));
            c.a = 1f;
            GL.Color(c);
            GL.Vertex3(p.x, p.y, 0f);
        }

        void Fan(Vector2[] poly, Color tint, bool textured)
        {
            if (poly.Length < 3) return;
            GL.Begin(GL.TRIANGLES);
            GL.Color(tint);
            for (int i = 1; i < poly.Length - 1; i++)
            {
                Point(poly[0], textured); Point(poly[i], textured); Point(poly[i + 1], textured);
            }
            GL.End();
        }

        static void Point(Vector2 p, bool textured)
        {
            if (textured) GL.TexCoord2(p.x / Screen.width, p.y / Screen.height);
            GL.Vertex3(p.x, p.y, 0f);
        }

        /// <summary>The rectangle cut by the fold line: the part beyond it (keepBeyond) or the part before it.</summary>
        Vector2[] Clip(Vector2[] poly, float d, bool keepBeyond)
        {
            var output = new System.Collections.Generic.List<Vector2>(8);
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
                float da = Vector2.Dot(a - corner, inward) - d, db = Vector2.Dot(b - corner, inward) - d;
                bool inA = keepBeyond ? da >= 0f : da < 0f;
                bool inB = keepBeyond ? db >= 0f : db < 0f;
                if (inA) output.Add(a);
                if (inA != inB) output.Add(Vector2.Lerp(a, b, da / (da - db)));
            }
            return output.ToArray();
        }
    }
}
