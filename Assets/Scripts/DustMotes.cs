using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Specks of dust glowing softly as they drift through the sunlit room.
    /// Pure atmosphere: soft additive sprites that always face the camera; no shadows, no collision.
    /// </summary>
    public class DustMotes : MonoBehaviour
    {
        public Material material;
        public int count = 46;
        public Vector3 min = new Vector3(-7.5f, 0.4f, -8.5f);
        public Vector3 max = new Vector3(7.5f, 8.6f, -0.4f);
        public float drift = 0.25f;
        public float size = 0.16f;
        public Color tint = new Color(1f, 0.9f, 0.7f, 0.3f);

        Transform[] motes;
        MeshRenderer[] renderers;
        Vector3[] home;
        float[] seed;
        MaterialPropertyBlock block;
        static readonly int TintId = Shader.PropertyToID("_TintColor");

        void Start()
        {
            motes = new Transform[count];
            renderers = new MeshRenderer[count];
            home = new Vector3[count];
            seed = new float[count];
            block = new MaterialPropertyBlock();
            var rng = new System.Random(7);
            for (int i = 0; i < count; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Mote";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                renderers[i] = mr;
                home[i] = new Vector3(
                    Mathf.Lerp(min.x, max.x, (float)rng.NextDouble()),
                    Mathf.Lerp(min.y, max.y, (float)rng.NextDouble()),
                    Mathf.Lerp(min.z, max.z, (float)rng.NextDouble()));
                seed[i] = (float)rng.NextDouble() * 100f;
                motes[i] = go.transform;
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
            float t = Time.time;
            for (int i = 0; i < motes.Length; i++)
            {
                float s = seed[i];
                Vector3 offset = new Vector3(
                    Mathf.PerlinNoise(s, t * 0.07f) - 0.5f,
                    Mathf.PerlinNoise(s + 17f, t * 0.05f) - 0.5f,
                    Mathf.PerlinNoise(s + 31f, t * 0.06f) - 0.5f) * (drift * 8f);
                motes[i].position = home[i] + offset;
                motes[i].rotation = face;
                float twinkle = 0.6f + 0.4f * Mathf.Sin(t * (1.1f + (s % 1f)) + s);
                motes[i].localScale = Vector3.one * size * (0.75f + 0.5f * (s % 1f));
                block.SetColor(TintId, new Color(tint.r, tint.g, tint.b, tint.a * twinkle));
                renderers[i].SetPropertyBlock(block);
            }
        }
    }
}
