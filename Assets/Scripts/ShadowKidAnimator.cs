using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Plays the artist's hand-drawn shadow kid (idle / walk frames) and lays its bean eyes over the head.
    /// The eyes carry the character: they blink, go wide in the air or when it wakes up, close into ^ ^
    /// after a hard landing or on reaching the window, look around when it is left standing, and
    /// get heavy-lidded if it is left long enough (say, while you rearrange the room).
    /// The frames all face right; ShadowPlayerVisual flips the whole visual to face left.
    /// Without a player (the menu) the kid just stands, looks around and dozes.
    /// </summary>
    public class ShadowKidAnimator : MonoBehaviour
    {
        public ShadowPlayer player;
        public SpriteRenderer body;
        public Sprite[] idleFrames = new Sprite[0];
        public Sprite[] walkFrames = new Sprite[0];
        [Tooltip("Per frame: head centre x, y (from the feet, facing right) and radius z, in world units")]
        public Vector3[] idleHeads = new Vector3[0];
        public Vector3[] walkHeads = new Vector3[0];

        [Header("Eyes (sizes and places in head radii)")]
        public SpriteRenderer nearEye;
        public SpriteRenderer farEye;
        public Sprite eyeOpen, eyeDrowsy, eyeHappy;
        public Vector2 nearEyePos = new Vector2(0.20f, -0.10f);
        public Vector2 farEyePos = new Vector2(0.64f, -0.06f);
        public Vector2 eyeSize = new Vector2(0.27f, 0.42f);
        public float farEyeWidth = 0.78f;
        public float wideScale = 1.18f;

        [Header("Moods")]
        public float glanceAfter = 3.5f;
        public float drowsyAfter = 12f;
        public float hardLanding = 6.5f;

        [Header("Timing")]
        public float idleFps = 6f;
        public float walkFpsSlow = 10f;
        public float walkFpsFast = 18f;
        public float walkSpeedFull = 5f;
        public float walkThreshold = 0.35f;
        [Tooltip("Walk frames held in the air (0-based)")]
        public int riseFrame = 3, fallFrame = 2;

        enum Mood { Open, Wide, Happy, Drowsy }

        static readonly int[] IdleOrder = { 0, 1, 2, 3, 4, 3, 2, 1 };

        float idleClock, walkClock;
        bool walking;
        float blinkIn, blinkClock = -1f;
        bool doubleBlink;
        Vector2 gaze, gazeVel;
        float widen = 1f;
        float stillTime, wakeTimer, landTimer;
        bool hadControl;
        GameController game;

        public string MoodName { get; private set; } = "Open";

        /// <summary>For scripted moves without physics (the jump into the goal): +1 rising, -1 falling, 0 off.</summary>
        public int ScriptedAir { get; set; }
        /// <summary>A scripted walk (walking into the goal's doorway): plays the walk at this speed while not 0.</summary>
        public float ScriptedWalk { get; set; }

        // ---- the big white safety pin on the collar (Resources/KidPin.png, from the ChatGPT design) ----
        // It hangs from its clasp and sways: it lags when the kid sets off or stops, bobs with each step,
        // flips up on a landing and trails a little while running.
        [Header("Safety pin")]
        [Tooltip("The clasp, in head radii from the head's centre; x towards where the kid faces")]
        public Vector2 pinPos = new Vector2(-0.42f, -1.02f);
        public float pinStiffness = 110f;
        [Tooltip("Fraction of critical damping: low, so it swings a few times")]
        public float pinDamping = 0.18f;
        const float PinPixelsPerHeadRadius = 178f;               // in KidPin.png: the design's head radius
        static readonly Vector2 PinPivot = new Vector2(0.198f, 0.793f); // the clasp's hole
        static readonly Vector2 PinAlong = new Vector2(0.757f, -0.653f); // clasp to coil, at rest
        const float PinLength = 0.16f;
        public SpriteRenderer Pin { get; private set; }
        float pinAngle, pinSpin;
        Vector2 pinLastWorld, pinLastVelocity;
        bool pinTracking;

        void OnEnable()
        {
            if (player != null) player.Landed += OnLanded;
        }

        void OnDisable()
        {
            if (player != null) player.Landed -= OnLanded;
        }

        void OnLanded(float speed)
        {
            if (speed > hardLanding) landTimer = 0.45f;
        }

        void Start()
        {
            game = FindAnyObjectByType<GameController>();
            CreatePin();
            blinkIn = Random.Range(1.2f, 3.5f);
            idleClock = Random.Range(0f, IdleOrder.Length);
            Apply(0f);
        }

        void LateUpdate() => Apply(Time.deltaTime);

        void Apply(float dt)
        {
            if (body == null) return;

            Vector2 v = player != null ? player.Velocity : Vector2.zero;
            bool control = player != null && player.HasControl;
            bool air = (control && !player.Grounded) || ScriptedAir != 0;
            bool moving = (control && !air && Mathf.Abs(v.x) > walkThreshold) || ScriptedWalk != 0f;
            if (ScriptedWalk != 0f) v.x = ScriptedWalk;

            // ---- body frame ----
            Sprite sprite;
            Vector3 head;
            if (air && walkFrames.Length > 0)
            {
                bool rising = ScriptedAir != 0 ? ScriptedAir > 0 : (player.Climbing || v.y > 0f);
                int f = Mathf.Clamp(rising ? riseFrame : fallFrame, 0, walkFrames.Length - 1);
                sprite = walkFrames[f];
                head = walkHeads[f];
                walking = false;
            }
            else if (moving && walkFrames.Length > 0)
            {
                if (!walking) walkClock = 0f;   // every walk starts on the first stride
                walking = true;
                float speed = Mathf.Clamp01(Mathf.Abs(v.x) / walkSpeedFull);
                walkClock += dt * Mathf.Lerp(walkFpsSlow, walkFpsFast, speed);
                int f = (int)walkClock % walkFrames.Length;
                sprite = walkFrames[f];
                head = walkHeads[f];
            }
            else
            {
                walking = false;
                idleClock += dt * idleFps;
                int f = IdleOrder[(int)idleClock % IdleOrder.Length] % Mathf.Max(1, idleFrames.Length);
                sprite = idleFrames.Length > 0 ? idleFrames[f] : body.sprite;
                head = idleHeads.Length > f ? idleHeads[f] : Vector3.zero;
            }
            body.sprite = sprite;

            // ---- mood ----
            if (control && !hadControl)
            {
                wakeTimer = 0.4f;    // back on the wall: eyes snap open
                stillTime = 0f;
            }
            hadControl = control;
            stillTime = air || moving ? 0f : stillTime + dt;
            wakeTimer -= dt;
            landTimer -= dt;

            Mood mood = Mood.Open;
            Vector2 gazeTarget = Vector2.zero;
            bool won = game != null && game.Mode == GameMode.Won;
            if (won || landTimer > 0f)
                mood = Mood.Happy;
            else if (air)
            {
                mood = Mood.Wide;
                gazeTarget.y = Mathf.Clamp(v.y / 10f, -1f, 1f) * 0.09f; // up when rising, down when falling
            }
            else if (wakeTimer > 0f)
                mood = Mood.Wide;
            else if (stillTime > drowsyAfter)
            {
                mood = Mood.Drowsy;
                gazeTarget.y = -0.03f;
            }
            else if (moving)
                gazeTarget.x = 0.05f;
            else if (stillTime > glanceAfter)
            {
                float phase = (stillTime - glanceAfter) % 4.5f;
                if (phase > 1.4f && phase < 2.6f) gazeTarget = new Vector2(-0.28f, 0.02f);   // over its shoulder
                else if (phase > 3.3f && phase < 3.8f) gazeTarget = new Vector2(0.04f, 0.12f); // up at the window
            }
            MoodName = mood.ToString();

            gaze = dt > 0f ? Vector2.SmoothDamp(gaze, gazeTarget, ref gazeVel, 0.09f, Mathf.Infinity, dt) : gazeTarget;
            float widenTarget = mood == Mood.Wide ? wideScale : 1f;
            widen = dt > 0f ? Mathf.Lerp(widen, widenTarget, 1f - Mathf.Exp(-18f * dt)) : widenTarget;
            float lid = mood == Mood.Happy ? 1f : Blink(dt, mood == Mood.Drowsy);

            // ---- eyes ----
            float r = head.z;
            var centre = new Vector2(head.x, head.y);
            Sprite eyeSprite = mood == Mood.Happy ? eyeHappy : mood == Mood.Drowsy ? eyeDrowsy : eyeOpen;
            Vector2 size = eyeSize * widen;
            Vector2 lift = Vector2.zero;
            if (mood == Mood.Happy)
            {
                size = new Vector2(eyeSize.x * 1.55f, eyeSize.y * 0.62f);
                lift.y = 0.06f; // cheeks push the eyes up
            }
            PlaceEye(nearEye, eyeSprite, centre + (nearEyePos + gaze + lift) * r, size * r, lid);
            PlaceEye(farEye, eyeSprite, centre + (farEyePos + gaze + lift) * r, new Vector2(size.x * farEyeWidth, size.y) * r, lid);
            PlacePin(centre + pinPos * r, r, dt, v, moving);
        }

        void CreatePin()
        {
            if (Pin != null || body == null) return;
            var texture = Resources.Load<Texture2D>("KidPin");
            if (texture == null) return;
            float headR = idleHeads.Length > 0 ? idleHeads[0].z : 0.183f;
            var go = new GameObject("SafetyPin") { layer = body.gameObject.layer };
            go.transform.SetParent(body.transform, false);
            Pin = go.AddComponent<SpriteRenderer>();
            Pin.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), PinPivot, PinPixelsPerHeadRadius / headR);
            Pin.sortingOrder = 2;
        }

        /// <summary>
        /// The pin hangs from its clasp. Its sway is a damped spring: the clasp's own acceleration (setting off,
        /// stopping, each step's bob, a landing) swings it like a pendulum; running leans it back a little.
        /// </summary>
        void PlacePin(Vector2 clasp, float r, float dt, Vector2 velocity, bool moving)
        {
            if (Pin == null) return;
            var t = Pin.transform;
            t.localPosition = new Vector3(clasp.x, clasp.y, -0.001f);
            if (dt <= 0f) { t.localRotation = Quaternion.Euler(0f, 0f, pinAngle); return; }

            Vector2 world = t.position;
            float facing = Mathf.Sign(body.transform.lossyScale.x);
            if (!pinTracking || (world - pinLastWorld).sqrMagnitude > 0.25f) // first frame or a teleport
            {
                pinTracking = true;
                pinLastWorld = world;
                pinLastVelocity = Vector2.zero;
            }
            Vector2 vel = (world - pinLastWorld) / dt;
            Vector2 acc = Vector2.ClampMagnitude((vel - pinLastVelocity) / dt, 80f);
            pinLastWorld = world;
            pinLastVelocity = vel;
            acc.x *= facing;                                        // into the kid's own frame (x towards its face)

            // the clasp's acceleration pushes the hanging pin the other way, like a pendulum
            float turned = pinAngle * Mathf.Deg2Rad;
            Vector2 along = new Vector2(PinAlong.x * Mathf.Cos(turned) - PinAlong.y * Mathf.Sin(turned),
                                        PinAlong.x * Mathf.Sin(turned) + PinAlong.y * Mathf.Cos(turned));
            float inertia = (along.x * -acc.y - along.y * -acc.x) / PinLength * Mathf.Rad2Deg * .14f;
            float lean = Mathf.Clamp(-velocity.x * facing * 2.2f, -12f, 12f);  // trails a little while running
            float k = pinStiffness, c = 2f * pinDamping * Mathf.Sqrt(pinStiffness);
            for (int s = 0; s < 2; s++)
            {
                float h = dt * .5f;
                pinSpin += (inertia - k * (pinAngle - lean) - c * pinSpin) * h;
                pinAngle += pinSpin * h;
            }
            pinAngle = Mathf.Clamp(pinAngle, -38f, 38f);
            t.localRotation = Quaternion.Euler(0f, 0f, pinAngle);
        }

        static void PlaceEye(SpriteRenderer eye, Sprite sprite, Vector2 pos, Vector2 size, float lid)
        {
            if (eye == null) return;
            if (sprite != null) eye.sprite = sprite;
            Vector2 unit = eye.sprite != null ? (Vector2)eye.sprite.bounds.size : Vector2.one;
            var t = eye.transform;
            t.localPosition = new Vector3(pos.x, pos.y - size.y * (1f - lid) * 0.25f, -0.002f); // lids close downward
            t.localScale = new Vector3(size.x / unit.x, Mathf.Max(0.02f, size.y * lid) / unit.y, 1f);
        }

        /// <summary>1 = open, about 0.1 = shut.</summary>
        float Blink(float dt, bool sleepy)
        {
            if (blinkClock < 0f)
            {
                blinkIn -= dt;
                if (blinkIn <= 0f)
                {
                    blinkClock = 0f;
                    doubleBlink = !sleepy && Random.value < 0.22f;
                }
                return 1f;
            }
            float length = sleepy ? 0.4f : 0.15f;   // a sleepy blink is slow and heavy
            blinkClock += dt;
            float span = doubleBlink ? length * 2.3f : length;
            if (blinkClock >= span)
            {
                blinkClock = -1f;
                blinkIn = sleepy ? Random.Range(1.5f, 3f) : Random.Range(2.2f, 5f);
                return 1f;
            }
            float t = blinkClock % (length * 1.3f);
            if (t > length) return 1f;
            return 1f - 0.9f * Mathf.Sin(Mathf.PI * t / length);
        }
    }
}
