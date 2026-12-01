using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Click and drag furniture across the floor, snapped to a grid, without overlaps.
    /// You take hold of a piece by its woven cloth handle (ClothHandle): pointing anywhere else does nothing.
    /// A movable piece without a handle can still be taken by its body.
    /// </summary>
    public class RoomEditor : MonoBehaviour
    {
        public Camera cam;
        public Transform roomRoot;
        [Tooltip("Where furniture may stand: x/width = world x, y/height = world z")]
        public Rect placementBounds = new Rect(-7.8f, -8.5f, 15.6f, 8.3f);
        public float grid = 0.25f;

        public bool editingEnabled = true;

        Furniture[] all;
        Furniture hovered;
        Furniture dragging;
        ClothHandle hoveredHandle, heldHandle;
        Vector3 grabOffset;
        readonly System.Collections.Generic.HashSet<Furniture> handled = new System.Collections.Generic.HashSet<Furniture>();

        public Furniture Hovered => hovered;
        public Furniture Dragging => dragging;

        // Ropes are pulled here too, with the mouse: take the handle and draw it down.
        PullRope hoveredRope, pullingRope;
        float pullStartY, metresPerPixel;
        public PullRope HoveredRope => hoveredRope;
        public PullRope PullingRope => pullingRope;

        void Awake()
        {
            all = roomRoot.GetComponentsInChildren<Furniture>();
            foreach (var f in all)
            {
                if (!f.movable) continue;
                var loop = f.transform.Find("Cloth handle");
                if (loop == null || loop.GetComponent<MeshFilter>() == null) continue;
                var handle = loop.gameObject.AddComponent<ClothHandle>();
                handle.Setup(f, cam);
                handled.Add(f);
            }
        }

        /// <summary>The handle to take a piece by (null if it has none).</summary>
        public static ClothHandle HandleOf(Furniture f) =>
            f == null ? null : f.GetComponentInChildren<ClothHandle>();

        /// <summary>What the pointer may take hold of under this ray: a cloth handle, or the body of a movable piece that has none.</summary>
        Furniture PickUnder(Ray ray, out ClothHandle handle, out PullRope rope)
        {
            handle = null;
            rope = null;
            if (!Physics.Raycast(ray, out var info, 200f)) return null;
            rope = info.collider.GetComponentInParent<PullRope>();
            if (rope != null) { if (rope.Pulled) rope = null; return null; }
            handle = info.collider.GetComponent<ClothHandle>();
            if (handle != null) return handle.Owner;
            var body = info.collider.GetComponentInParent<Furniture>();
            return body != null && body.movable && !handled.Contains(body) ? body : null;
        }

        void Update()
        {
            if (!editingEnabled || cam == null)
            {
                LetGo();
                SetHover(null, null);
                return;
            }

            Ray ray = cam.ScreenPointToRay(GameInput.MousePosition);

            if (pullingRope != null)
            {
                if (!GameInput.MouseHeld || pullingRope.Pulled)
                {
                    pullingRope.Release();
                    pullingRope = null;
                    return;
                }
                pullingRope.Draw((pullStartY - GameInput.MousePosition.y) * metresPerPixel);
                return;
            }

            if (dragging == null)
            {
                Furniture hit = PickUnder(ray, out var handle, out var rope);
                SetHover(hit, handle);
                hoveredRope = rope;

                if (rope != null && GameInput.MouseDown)
                {
                    pullingRope = rope;
                    rope.Grab();
                    pullStartY = GameInput.MousePosition.y;
                    // pixels -> metres at the rope, so the handle stays under the hand
                    Vector3 at = rope.ropeRoot.position;
                    float distance = Vector3.Dot(at - cam.transform.position, cam.transform.forward);
                    metresPerPixel = 2f * distance * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
                    return;
                }

                if (hit != null && GameInput.MouseDown && FloorPoint(ray, out var fp))
                {
                    dragging = hit;
                    grabOffset = hit.TargetPosition - fp;
                    grabOffset.y = 0f;
                    heldHandle = handle;
                    if (heldHandle != null)
                    {
                        heldHandle.Grab(GameInput.MousePosition);
                        hit.Towed = true;
                    }
                }
            }
            else
            {
                if (!GameInput.MouseHeld)
                {
                    LetGo();
                    return;
                }
                if (FloorPoint(ray, out var fp))
                {
                    Vector3 target = fp + grabOffset;
                    target.x = Mathf.Round(target.x / grid) * grid;
                    target.z = Mathf.Round(target.z / grid) * grid;
                    TryMove(dragging, ClampToBounds(dragging, target));
                }
            }
        }

        void LetGo()
        {
            if (pullingRope != null) pullingRope.Release();
            pullingRope = null;
            hoveredRope = null;
            if (dragging != null) dragging.Towed = false;
            dragging = null;
            if (heldHandle != null) heldHandle.Release();
            heldHandle = null;
        }

        void SetHover(Furniture f, ClothHandle handle)
        {
            if (handle != hoveredHandle)
            {
                hoveredHandle = handle;
                if (handle != null) handle.Nudge();
            }
            if (hovered == f) return;
            if (hovered != null) hovered.SetHighlight(false);
            hovered = f;
            if (hovered != null && hovered.movable) hovered.SetHighlight(true);
        }

        static bool FloorPoint(Ray ray, out Vector3 point)
        {
            var floor = new Plane(Vector3.up, Vector3.zero);
            if (floor.Raycast(ray, out float d))
            {
                point = ray.GetPoint(d);
                return true;
            }
            point = default;
            return false;
        }

        Vector3 ClampToBounds(Furniture f, Vector3 p)
        {
            float hx = f.footprint.x * 0.5f, hz = f.footprint.y * 0.5f;
            p.x = Mathf.Clamp(p.x, placementBounds.xMin + hx, placementBounds.xMax - hx);
            p.z = Mathf.Clamp(p.z, placementBounds.yMin + hz, placementBounds.yMax - hz);
            p.y = 0f;
            return p;
        }

        /// <summary>Try the full move, then slide along each axis, so furniture glides along obstacles.</summary>
        public bool TryMove(Furniture f, Vector3 target)
        {
            Vector3 cur = f.TargetPosition;
            if (IsFree(f, target)) { f.MoveTo(target); return true; }
            var alongX = new Vector3(target.x, 0f, cur.z);
            if (IsFree(f, alongX)) { f.MoveTo(alongX); return true; }
            var alongZ = new Vector3(cur.x, 0f, target.z);
            if (IsFree(f, alongZ)) { f.MoveTo(alongZ); return true; }
            return false;
        }

        public bool IsFree(Furniture f, Vector3 pos)
        {
            Rect mine = Shrink(f.FootprintAt(pos), 0.001f);
            foreach (var other in all)
            {
                if (other == f) continue;
                if (mine.Overlaps(other.FootprintAt(other.TargetPosition))) return false;
            }
            return true;
        }

        /// <summary>Finish any glide in progress, so the wall is final before the shadow steps onto it.</summary>
        public void SettleAll()
        {
            LetGo();
            foreach (var f in all) f.Settle();
        }

        static Rect Shrink(Rect r, float by)
        {
            return new Rect(r.x + by, r.y + by, r.width - 2f * by, r.height - 2f * by);
        }
    }
}
