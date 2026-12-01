using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>A piece of furniture standing on the floor. Its pivot is at floor level.</summary>
    public class Furniture : MonoBehaviour
    {
        public string displayName = "Furniture";
        [Tooltip("Floor footprint: x = width, y = depth (world z)")]
        public Vector2 footprint = Vector2.one;
        public bool movable = true;

        Renderer[] renderers;
        MaterialPropertyBlock block;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            AddFloorContact();
        }

        void AddFloorContact()
        {
            // A diffuse patch above the boards and rug, attached to the moving piece.
            var contact = new GameObject("Floor contact") { layer = gameObject.layer };
            contact.transform.SetParent(transform, false);
            contact.transform.localPosition = Vector3.up * 0.036f;
            contact.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            contact.transform.localScale = new Vector3(footprint.x * 1.9f + 0.32f, footprint.y * 1.9f + 0.32f, 1f);
            contact.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var patch = contact.AddComponent<MeshRenderer>();
            patch.sharedMaterial = Resources.Load<Material>("FurnitureContact");
            patch.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            patch.receiveShadows = false;
        }

        public Rect FootprintAt(Vector3 pos)
        {
            return new Rect(pos.x - footprint.x * 0.5f, pos.z - footprint.y * 0.5f, footprint.x, footprint.y);
        }

        // ---------- smooth movement ----------
        // Dragging sets a snapped target; the furniture glides there, and its shadow glides with it.

        [Tooltip("How quickly dragged furniture catches up with the cursor")]
        public float followSharpness = 22f;
        [Tooltip("While pulled by its cloth handle it trails the hand a little, so the handle visibly swings toward it")]
        public float towSharpness = 14f;
        Vector3 target;
        bool moving;

        /// <summary>True while the player pulls it by its cloth handle.</summary>
        public bool Towed { get; set; }

        /// <summary>Where this piece is going (or is). Overlap checks use this, not the in-between position.</summary>
        public Vector3 TargetPosition => moving ? target : transform.position;
        public bool IsMoving => moving;

        public void MoveTo(Vector3 p)
        {
            target = p;
            moving = true;
        }

        /// <summary>Put the piece somewhere directly, cancelling any glide in progress.</summary>
        public void PlaceAt(Vector3 p)
        {
            moving = false;
            transform.position = p;
        }

        /// <summary>Jump straight to the target (before the shadow world freezes the room).</summary>
        public void Settle()
        {
            if (!moving) return;
            transform.position = target;
            moving = false;
        }

        void Update()
        {
            if (!moving) return;
            float sharpness = Towed ? Mathf.Min(followSharpness, towSharpness) : followSharpness;
            float k = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, target, k);
            if ((transform.position - target).sqrMagnitude < 1e-6f)
            {
                transform.position = target;
                moving = false;
            }
        }

        /// <summary>Brighten every material of the piece while hovered (models have several: wood, paint, books...).</summary>
        public void SetHighlight(bool on)
        {
            foreach (var r in renderers)
            {
                var shared = r.sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (!on || shared[m] == null || !shared[m].HasProperty(ColorId))
                    {
                        r.SetPropertyBlock(null, m);
                        continue;
                    }
                    Color c = shared[m].GetColor(ColorId);
                    block.Clear();
                    block.SetColor(ColorId, new Color(c.r * 1.3f, c.g * 1.3f, c.b * 1.3f, c.a));
                    r.SetPropertyBlock(block, m);
                }
            }
        }
    }
}
