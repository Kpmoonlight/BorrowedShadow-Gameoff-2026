using System.Collections.Generic;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Warm fairy lights strung in swags along the top of the wall, with little paper stars hanging from them.
    /// Pure decoration: above the shadow play area, no shadows, no collision. Bulbs twinkle, stars sway.
    /// </summary>
    public class StringLights : MonoBehaviour
    {
        public float[] anchorsX = { -8f, -4f, 0f, 4f, 8f };
        public float anchorY = 8.95f;
        public float sag = 0.38f;
        public float z = -0.07f;
        public float bulbSpacing = 0.46f;
        public Material wireMaterial, bulbMaterial, haloMaterial, starMaterial;
        public Color haloColor = new Color(1f, 0.8f, 0.5f, 0.34f);
        public float haloSize = 0.6f;
        public float starSize = 0.34f;
        public float threadLength = 0.32f;
        [Tooltip("Keep stars away from the goal window")]
        public Rect avoid;

        readonly List<Transform> halos = new List<Transform>();
        readonly List<float> haloPhase = new List<float>();
        readonly List<Transform> stars = new List<Transform>();
        readonly List<Vector3> starPivot = new List<Vector3>();
        readonly List<LineRenderer> threads = new List<LineRenderer>();
        MaterialPropertyBlock block;
        static readonly int TintId = Shader.PropertyToID("_TintColor");

        Vector3 Curve(float x0, float x1, float t) =>
            new Vector3(Mathf.Lerp(x0, x1, t), anchorY - sag * 4f * t * (1f - t), z);

        void Start()
        {
            block = new MaterialPropertyBlock();
            var rng = new System.Random(3);
            for (int s = 0; s < anchorsX.Length - 1; s++)
            {
                float x0 = anchorsX[s], x1 = anchorsX[s + 1];

                var wire = Line("Wire", 0.022f, wireMaterial);
                wire.positionCount = 17;
                for (int k = 0; k <= 16; k++) wire.SetPosition(k, Curve(x0, x1, k / 16f));

                int count = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / bulbSpacing));
                for (int k = 1; k < count; k++)
                {
                    Vector3 p = Curve(x0, x1, k / (float)count) + Vector3.down * 0.05f;
                    var bulb = Make(PrimitiveType.Sphere, "Bulb", bulbMaterial, p, Vector3.one * 0.085f);
                    var halo = Make(PrimitiveType.Quad, "Glow", haloMaterial, p + Vector3.back * 0.01f, Vector3.one * haloSize);
                    halos.Add(halo);
                    haloPhase.Add((float)rng.NextDouble() * 10f);
                }

                // a paper star under the middle of the swag, unless it would cover the goal window
                Vector3 low = Curve(x0, x1, 0.5f);
                var keepOut = new Rect(avoid.x - 0.8f, avoid.y - 0.3f, avoid.width + 1.6f, avoid.height + 2f);
                if (avoid.width > 0f && keepOut.Contains(new Vector2(low.x, low.y - threadLength))) continue;
                var thread = Line("Thread", 0.01f, wireMaterial);
                thread.positionCount = 2;
                threads.Add(thread);
                stars.Add(Make(PrimitiveType.Quad, "PaperStar", starMaterial, low, Vector3.one * starSize));
                starPivot.Add(low);
            }
        }

        LineRenderer Line(string name, float width, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = width;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 2;
            return lr;
        }

        Transform Make(PrimitiveType type, string name, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float t = Time.time;
            Quaternion face = cam.transform.rotation;

            for (int i = 0; i < halos.Count; i++)
            {
                halos[i].rotation = face;
                float twinkle = 0.72f + 0.28f * Mathf.Sin(t * 1.6f + haloPhase[i]) * Mathf.Sin(t * 0.37f + haloPhase[i] * 2f);
                block.SetColor(TintId, new Color(haloColor.r, haloColor.g, haloColor.b, haloColor.a * twinkle));
                halos[i].GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }

            for (int i = 0; i < stars.Count; i++)
            {
                float angle = Mathf.Sin(t * 1.1f + i * 1.7f) * 9f;
                Vector3 hang = Quaternion.Euler(0f, 0f, angle) * Vector3.down * threadLength;
                Vector3 pos = starPivot[i] + hang;
                stars[i].position = pos + Vector3.down * starSize * 0.4f;
                stars[i].rotation = face * Quaternion.Euler(0f, 0f, angle * 1.5f);
                threads[i].SetPosition(0, starPivot[i]);
                threads[i].SetPosition(1, pos);
            }
        }
    }
}
