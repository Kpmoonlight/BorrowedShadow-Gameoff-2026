using System;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>The little shadow that walks on the wall. Lives entirely in Unity 2D physics (the XY plane).</summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class ShadowPlayer : MonoBehaviour
    {
        public float moveSpeed = 5f;
        public float groundAccel = 70f;
        public float airAccel = 45f;
        public float jumpHeight = 2.3f;
        public float gravityScale = 3f;
        public float coyoteTime = 0.1f;
        public float jumpBufferTime = 0.12f;

        [Header("Feel")]
        [Tooltip("Falling is heavier than rising, so jumps feel snappy instead of floaty")]
        public float fallGravityMultiplier = 1.6f;
        [Tooltip("A short hang at the top of a held jump, to aim the landing")]
        public float apexGravityMultiplier = 0.55f;
        public float apexThreshold = 1.2f;
        public float maxFallSpeed = 16f;

        [Tooltip("Visual root (kept for older scenes; ShadowPlayerVisual animates it)")]
        public Transform visual;
        [HideInInspector] public float maxResolveHeight = 9f; // older rule (lift on top of any shadow); kept for saved scenes
        [Tooltip("A shadow that lands on the kid may lift it by this much at most, like a stair")]
        public float maxStepUp = 0.3f;
        [Tooltip("Otherwise it is squeezed out sideways, up to this far")]
        public float maxSqueeze = 1f;   // 4 before 2026-12-02: a shadow dropped on the kid could carry it through a shadow wall

        [Header("Rope shadows are ladders")]
        public float climbSpeed = 3.2f;
        [Tooltip("Half-width of the strip around a rope's shadow where the kid can take hold")]
        public float ladderReach = 0.32f;

        /// <summary>Rope shadows on the wall, refreshed by GameController while on the wall.</summary>
        public readonly System.Collections.Generic.List<Rect> Ladders = new System.Collections.Generic.List<Rect>();
        public bool Climbing { get; private set; }
        int ladder = -1;
        float regrabAfter;

        // The kid lives on the wall, a hair in front of the skirting board, so the room's skirting never hides its feet.
        const float WallDepth = -0.09f;

        Rigidbody2D rb;
        CapsuleCollider2D col;
        readonly RaycastHit2D[] hits = new RaycastHit2D[8];
        float coyote, buffer;
        bool jumping;
        bool control;
        float lastAirVy;
        Vector3 spawn;

        public event Action Jumped;
        /// <summary>Fired on touching down, with the downward speed of the impact.</summary>
        public event Action<float> Landed;

        public bool Grounded { get; private set; }
        public bool HasControl => control;
        public int Facing { get; private set; } = 1;
        public Vector2 Velocity => rb != null && rb.simulated ? rb.linearVelocity : Vector2.zero;
        public Bounds WorldBounds => col.bounds;
        public Vector2 Size => col.size;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<CapsuleCollider2D>();
            rb.gravityScale = gravityScale;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            col.sharedMaterial = new PhysicsMaterial2D("ShadowNoFriction") { friction = 0f, bounciness = 0f };
            var p = transform.position;
            if (p.z > WallDepth) transform.position = new Vector3(p.x, p.y, WallDepth);
            spawn = transform.position;
            SetControl(false);
        }

        public void SetControl(bool on)
        {
            control = on;
            Climbing = false;
            ladder = -1;
            rb.linearVelocity = Vector2.zero;
            rb.simulated = on;
            rb.gravityScale = gravityScale;
            buffer = 0f;
            jumping = false;
            lastAirVy = 0f;
        }

        /// <summary>
        /// Called when entering shadow mode. If the rearranged shadows now cover the kid, it may step up a
        /// little (a stair's height at most); otherwise it is squeezed out sideways to the nearest free spot,
        /// and falls from there if nothing is under it. It is never lifted onto a shadow's top: a shadow that
        /// lands on the kid is not a lift. No room either way: back to the start.
        /// </summary>
        public void ResolveOverlap()
        {
            Physics2D.SyncTransforms();
            Vector3 p = transform.position;
            if (Free(p)) return;
            for (float up = 0.05f; up <= maxStepUp + 1e-4f; up += 0.05f)
                if (Free(p + Vector3.up * up)) { Place(p + Vector3.up * up); return; }
            for (float side = 0.05f; side <= maxSqueeze + 1e-4f; side += 0.05f)
            {
                if (Free(p + Vector3.left * side)) { Place(p + Vector3.left * side); return; }
                if (Free(p + Vector3.right * side)) { Place(p + Vector3.right * side); return; }
            }
            Place(spawn);
        }

        bool Free(Vector3 p) =>
            Physics2D.OverlapCapsule((Vector2)p + col.offset, col.size * 0.96f, col.direction, 0f) == null;

        void Place(Vector3 p)
        {
            transform.position = p;
            Physics2D.SyncTransforms();
        }

        /// <summary>Turn to face a way (scripted moments, e.g. walking into the goal's doorway).</summary>
        public void Face(int dir) { if (dir != 0) Facing = dir > 0 ? 1 : -1; }

        public void Teleport(Vector2 center)
        {
            var p = new Vector3(center.x, center.y, transform.position.z);
            transform.position = p;
            rb.position = center;
            rb.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }

        void Update()
        {
            if (!control) return;
            if (GameInput.ConsumeJumpPressed())
            {
                // W / Up next to a rope's shadow takes hold of it instead of jumping; Space always jumps.
                bool climbKey = !GameInput.JumpWasSpace;
                if (!(climbKey && (Climbing || LadderAt(transform.position) >= 0))) buffer = jumpBufferTime;
            }
        }

        /// <summary>The rope shadow within reach of the kid's middle, or -1.</summary>
        int LadderAt(Vector2 centre)
        {
            for (int i = 0; i < Ladders.Count; i++)
            {
                Rect r = Ladders[i];
                if (centre.x >= r.center.x - ladderReach && centre.x <= r.center.x + ladderReach &&
                    centre.y >= r.yMin - col.size.y * 0.3f && centre.y <= r.yMax + col.size.y * 0.2f)
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// On a rope's shadow: no gravity, W / S climb, the kid slides to the rope's line. Space jumps off
        /// (with A / D to aim); going down past the rope's end lets go. The top of the rope is as high as it goes.
        /// </summary>
        void Climb(float dt)
        {
            Rect r = Ladders[ladder];
            Vector2 v = Vector2.zero;
            float climb = GameInput.Climb;
            v.y = climb * climbSpeed;
            Vector2 pos = rb.position;
            float half = col.size.y * 0.5f;
            if (pos.y + half * 0.2f >= r.yMax && v.y > 0f) v.y = 0f;                // the rope ends here
            v.x = (r.center.x - pos.x) / Mathf.Max(dt, 1e-4f) * 0.25f;              // ease onto the rope's line
            if (Mathf.Abs(GameInput.Move) > 0.01f) Facing = GameInput.Move > 0f ? 1 : -1;

            if (buffer > 0f)                                                          // jump off
            {
                buffer = 0f;
                Climbing = false;
                ladder = -1;
                regrabAfter = 0.3f;
                rb.gravityScale = gravityScale;
                float g = Mathf.Abs(Physics2D.gravity.y) * gravityScale;
                rb.linearVelocity = new Vector2(GameInput.Move * moveSpeed, Mathf.Sqrt(2f * g * jumpHeight * 0.75f));
                jumping = true;
                Jumped?.Invoke();
                return;
            }
            if (pos.y - half < r.yMin - half * 0.6f && climb < 0f)                   // slid off the bottom
            {
                Climbing = false;
                ladder = -1;
                regrabAfter = 0.25f;
                rb.gravityScale = gravityScale;
                return;
            }
            rb.gravityScale = 0f;
            rb.linearVelocity = v;
        }

        void FixedUpdate()
        {
            if (!control) return;
            float dt = Time.fixedDeltaTime;

            regrabAfter -= dt;
            if (!Climbing && regrabAfter <= 0f && GameInput.Climb > 0.5f)
            {
                int i = LadderAt(rb.position);
                if (i >= 0) { Climbing = true; ladder = i; jumping = false; buffer = 0f; }
            }
            if (Climbing)
            {
                if (ladder < 0 || ladder >= Ladders.Count) { Climbing = false; ladder = -1; }
                else
                {
                    Grounded = false;
                    Climb(dt);
                    lastAirVy = 0f;
                    return;
                }
            }

            bool wasGrounded = Grounded;
            Grounded = false;
            int n = col.Cast(Vector2.down, hits, 0.06f);
            for (int i = 0; i < n; i++)
                if (hits[i].normal.y > 0.5f) { Grounded = true; break; }
            if (Grounded && !wasGrounded && lastAirVy < -0.5f) Landed?.Invoke(-lastAirVy);

            coyote = Grounded ? coyoteTime : coyote - dt;
            buffer -= dt;

            Vector2 v = rb.linearVelocity;
            float target = GameInput.Move * moveSpeed;
            v.x = Mathf.MoveTowards(v.x, target, (Grounded ? groundAccel : airAccel) * dt);
            if (Mathf.Abs(target) > 0.01f) Facing = target > 0f ? 1 : -1;

            if (buffer > 0f && coyote > 0f)
            {
                // Jump speed comes from the base gravity, so the jump height stays what the rooms were built for.
                float g = Mathf.Abs(Physics2D.gravity.y) * gravityScale;
                v.y = Mathf.Sqrt(2f * g * jumpHeight);
                buffer = 0f;
                coyote = 0f;
                jumping = true;
                Jumped?.Invoke();
            }

            // Short hop when jump is released early.
            if (jumping && !GameInput.JumpHeld && v.y > 0f)
            {
                v.y *= 0.5f;
                jumping = false;
            }
            if (v.y <= 0f) jumping = false;

            float mult = 1f;
            if (!Grounded)
            {
                if (Mathf.Abs(v.y) < apexThreshold && GameInput.JumpHeld) mult = apexGravityMultiplier;
                else if (v.y < 0f) mult = fallGravityMultiplier;
            }
            rb.gravityScale = gravityScale * mult;
            v.y = Mathf.Max(v.y, -maxFallSpeed);

            rb.linearVelocity = v;
            lastAirVy = Grounded ? 0f : v.y;
        }
    }
}
