using System.Collections;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// A rope hanging in the 3D room. You pull it with the mouse in the room: take its handle (or the cord just
    /// above), draw it down; past most of the way it clicks, stays down and its mechanism changes the room.
    /// Let go too early and it rises back. On the wall its shadow is a ladder the kid can climb
    /// (<see cref="LadderRect"/>, used by GameController for ShadowPlayer).
    /// </summary>
    public class PullRope : MonoBehaviour
    {
        [Tooltip("Moved down when pulled (cord + handle)")]
        public Transform ropeRoot;
        [Tooltip("The handle; its shadow is the bottom of the ladder")]
        public ShadowCaster handleCaster;
        public Mechanism mechanism;
        public float pullDistance = 0.8f;
        public float pullTime = 0.35f;
        [Tooltip("Share of pullDistance that makes it click")]
        public float clickAt = 0.8f;

        public bool Pulled { get; private set; }
        public bool Held { get; private set; }
        /// <summary>0 = hanging, 1 = all the way down.</summary>
        public float Drawn { get; private set; }

        Vector3 restPosition;
        ShadowCaster cordCaster, extCaster;
        float springVelocity;
        bool ready;

        void Awake() => Prepare();

        void Prepare()
        {
            if (ready || ropeRoot == null) return;
            ready = true;
            restPosition = ropeRoot.localPosition;
            var cord = ropeRoot.Find("Cord");
            if (cord != null) cordCaster = cord.GetComponent<ShadowCaster>();
            var ext = ropeRoot.Find("CordExt");
            if (ext != null) extCaster = ext.GetComponent<ShadowCaster>();
            // Something for the mouse to take hold of: the handle and the cord's lowest metre.
            var grip = new GameObject("Grip") { layer = gameObject.layer };
            grip.transform.SetParent(ropeRoot, false);
            var box = grip.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.55f, 0f);
            box.size = new Vector3(0.5f, 1.3f, 0.5f);
        }

        /// <summary>The shadow of the cord and handle on the wall, which the kid can climb. False if it falls nowhere.</summary>
        public bool LadderRect(ShadowWall wall, out Rect rect)
        {
            rect = default;
            bool any = false;
            if (cordCaster != null && wall.TryGetBounds(cordCaster, out Rect c)) { rect = c; any = true; }
            if (handleCaster != null && wall.TryGetBounds(handleCaster, out Rect h)) { rect = any ? Union(rect, h) : h; any = true; }
            return any;
        }

        static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        // ---- pulled with the mouse ----

        public void Grab()
        {
            Prepare();
            if (Pulled) return;
            Held = true;
        }

        /// <summary>How far the hand has drawn it down, in metres (any value; it is clamped).</summary>
        public void Draw(float metres)
        {
            if (!Held || Pulled) return;
            // a little give at the end, like a cord taking the weight
            float d = Mathf.Max(0f, metres);
            float limit = pullDistance * 1.05f;
            d = d < pullDistance ? d : pullDistance + (limit - pullDistance) * (1f - Mathf.Exp(-(d - pullDistance) * 4f));
            Drawn = Mathf.Clamp01(d / pullDistance);
            ropeRoot.localPosition = restPosition + Vector3.down * d;
            if (Drawn >= clickAt)
            {
                Pulled = true;
                Held = false;
                StartCoroutine(SettleDown());
            }
        }

        public void Release()
        {
            Held = false;
        }

        IEnumerator SettleDown()
        {
            Vector3 from = ropeRoot.localPosition;
            Vector3 to = restPosition + Vector3.down * pullDistance;
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / .12f);
                ropeRoot.localPosition = Vector3.Lerp(from, to, t);
                yield return null;
            }
            Drawn = 1f;
            yield return new WaitForSeconds(.15f);
            if (mechanism != null) mechanism.Trigger();
        }

        void Update()
        {
            if (!ready || Held || Pulled || Drawn <= 0f) return;
            // let go too early: it rises back with a small bounce
            float y = Drawn * pullDistance;
            springVelocity += (-y * 90f - springVelocity * 9f) * Time.deltaTime;
            y = Mathf.Max(0f, y + springVelocity * Time.deltaTime);
            if (y <= 0.0005f && Mathf.Abs(springVelocity) < 0.05f) { y = 0f; springVelocity = 0f; }
            Drawn = y / pullDistance;
            ropeRoot.localPosition = restPosition + Vector3.down * y;
        }

        /// <summary>Pulled in one go (kept for scripts that pull without the mouse).</summary>
        public IEnumerator PullRoutine()
        {
            Prepare();
            if (Pulled) yield break;
            Pulled = true;
            Vector3 from = ropeRoot.localPosition;
            Vector3 to = restPosition + Vector3.down * pullDistance;
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / pullTime);
                float k = 1f - (1f - t) * (1f - t);
                ropeRoot.localPosition = Vector3.Lerp(from, to, k);
                yield return null;
            }
            Drawn = 1f;
            if (mechanism != null) mechanism.Trigger();
        }
    }
}
