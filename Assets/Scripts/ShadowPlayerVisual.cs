using System.Collections;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Makes the shadow feel alive: stretch on take-off, squash on landing, lean into the run,
    /// a slow breath while standing, and little puffs of shadow-dust on hard landings.
    /// Only the visual moves; the collider never changes size.
    /// </summary>
    public class ShadowPlayerVisual : MonoBehaviour
    {
        public ShadowPlayer player;
        public Transform visual;
        public Material puffMaterial;
        public float halfHeight = 0.45f;

        Vector2 squash = Vector2.one;
        Vector2 squashVel;
        float lean, facingScale = 1f;

        void OnEnable()
        {
            if (player == null) return;
            player.Jumped += OnJumped;
            player.Landed += OnLanded;
        }

        void OnDisable()
        {
            if (player == null) return;
            player.Jumped -= OnJumped;
            player.Landed -= OnLanded;
        }

        void OnJumped() => squash = new Vector2(0.78f, 1.24f);

        void OnLanded(float speed)
        {
            float k = Mathf.Clamp01(speed / 14f);
            squash = new Vector2(1f + 0.38f * k, 1f - 0.32f * k);
            if (speed > 6f && puffMaterial != null) StartCoroutine(Puffs(k));
        }

        void Update()
        {
            if (visual == null || player == null) return;
            float dt = Time.deltaTime;

            squash.x = Mathf.SmoothDamp(squash.x, 1f, ref squashVel.x, 0.07f);
            squash.y = Mathf.SmoothDamp(squash.y, 1f, ref squashVel.y, 0.07f);

            Vector2 v = player.Velocity;
            float sx = squash.x, sy = squash.y;
            if (player.HasControl && !player.Grounded)
            {
                // Stretched along the direction of travel when moving fast vertically.
                float s = Mathf.Clamp(Mathf.Abs(v.y) / 30f, 0f, 0.12f);
                sy *= 1f + s;
                sx *= 1f - s * 0.7f;
            }
            else if (player.HasControl && Mathf.Abs(v.x) < 0.1f)
            {
                sy *= 1f + 0.025f * Mathf.Sin(Time.time * 3.2f); // breathing
            }

            float targetLean = player.HasControl ? Mathf.Clamp(-v.x * 2.2f, -11f, 11f) : 0f;
            lean = Mathf.Lerp(lean, targetLean, 1f - Mathf.Exp(-12f * dt));
            facingScale = Mathf.MoveTowards(facingScale, player.Facing, dt * 14f); // quick turn instead of a pop

            visual.localScale = new Vector3(sx * facingScale, sy, 1f);
            visual.localPosition = new Vector3(0f, -halfHeight * (1f - sy), 0f); // feet stay planted
            visual.localRotation = Quaternion.Euler(0f, 0f, lean);
        }

        IEnumerator Puffs(float strength)
        {
            Vector3 feet = player.transform.position + new Vector3(0f, -halfHeight + 0.05f, 0.01f);
            var puffs = new Transform[4];
            var dirs = new Vector3[4];
            for (int i = 0; i < puffs.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = puffMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                puffs[i] = go.transform;
                float side = i < 2 ? -1f : 1f;
                dirs[i] = new Vector3(side * (0.9f + 0.5f * (i % 2)), 0.25f + 0.2f * (i % 2), 0f);
                puffs[i].position = feet + new Vector3(side * 0.12f, 0f, 0f);
            }

            float t = 0f, life = 0.38f;
            while (t < life)
            {
                t += Time.deltaTime;
                float k = t / life;
                float size = Mathf.Lerp(0.08f, 0.2f + 0.08f * strength, Mathf.Sqrt(k)) * (1f - k * k);
                for (int i = 0; i < puffs.Length; i++)
                {
                    puffs[i].position += dirs[i] * Time.deltaTime * (1f - k);
                    puffs[i].localScale = new Vector3(size, size * 0.8f, 0.01f);
                }
                yield return null;
            }
            foreach (var p in puffs) Destroy(p.gameObject);
        }
    }
}
