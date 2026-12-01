using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Time of day. Each stage is a parallel light direction, written as how far the light travels
    /// sideways (x) and downward (y) for every unit it travels toward the wall (z).
    /// Morning and evening suns are low, so shadows climb high up the wall and slide sideways;
    /// the noon sun is high, so shadows sink low.
    /// Moving between stages sweeps the sun across the sky, so shadows animate continuously.
    /// </summary>
    public class SunController : MonoBehaviour
    {
        public Light sunLight;
        [Tooltip("Soft shadowless light from above, tinted by the sky, so nothing in the room goes dark and cold")]
        public Light fillLight;
        public float fillIntensity = 0.3f;
        [Tooltip("Cameras whose background shows the sky colour")]
        public Camera[] skyCameras = new Camera[0];

        public string[] stageNames = { "Dawn", "Morning", "Noon", "Afternoon", "Dusk" };

        [Tooltip("x = sideways per unit depth (+ moves shadows right), y = drop per unit depth")]
        public Vector2[] stages =
        {
            new Vector2(0.70f, 0.22f),
            new Vector2(0.35f, 0.40f),
            new Vector2(0.00f, 0.60f),
            new Vector2(-0.35f, 0.40f),
            new Vector2(-0.70f, 0.22f),
        };

        public Color[] lightColors =
        {
            new Color(1.00f, 0.74f, 0.55f),
            new Color(1.00f, 0.93f, 0.80f),
            new Color(1.00f, 0.98f, 0.94f),
            new Color(1.00f, 0.88f, 0.70f),
            new Color(1.00f, 0.58f, 0.36f),
        };
        public float[] lightIntensities = { 0.95f, 1.05f, 1.1f, 1.05f, 0.95f };
        public Color[] ambientColors =
        {
            new Color(0.40f, 0.34f, 0.42f),
            new Color(0.36f, 0.37f, 0.44f),
            new Color(0.38f, 0.40f, 0.46f),
            new Color(0.40f, 0.36f, 0.38f),
            new Color(0.42f, 0.30f, 0.34f),
        };
        public Color[] skyColors =
        {
            new Color(0.52f, 0.44f, 0.58f),
            new Color(0.46f, 0.60f, 0.74f),
            new Color(0.55f, 0.72f, 0.86f),
            new Color(0.62f, 0.58f, 0.56f),
            new Color(0.48f, 0.24f, 0.30f),
        };

        public int stage = 2;
        [Tooltip("Stages the room allows (e.g. a curtain hides the morning sun)")]
        public int minStage = 0;
        public int maxStage = 4;
        [Tooltip("Shown when some stages are locked")]
        public string lockedReason = "";
        public float turnSharpness = 7f;
        public bool inputEnabled = true;

        float time;      // continuous position along the stages, 0 .. StageCount-1
        Vector3 current;

        public Vector3 Direction => current;
        public int StageCount => stages.Length;
        public float TimePosition => time;
        public bool IsAllowed(int i) => i >= minStage && i <= maxStage;
        public bool HasLockedStages => minStage > 0 || maxStage < stages.Length - 1;
        public string StageName(int i) => i >= 0 && i < stageNames.Length ? stageNames[i] : i.ToString();

        void Awake()
        {
            minStage = Mathf.Clamp(minStage, 0, stages.Length - 1);
            maxStage = Mathf.Clamp(maxStage, minStage, stages.Length - 1);
            stage = Mathf.Clamp(stage, minStage, maxStage);
            time = stage;
            Apply();
        }

        public void SetStage(int s, bool instant = false)
        {
            stage = Mathf.Clamp(s, minStage, maxStage);
            if (instant) SnapToTarget();
        }

        public void SetAllowedRange(int min, int max)
        {
            minStage = Mathf.Clamp(min, 0, stages.Length - 1);
            maxStage = Mathf.Clamp(max, minStage, stages.Length - 1);
            stage = Mathf.Clamp(stage, minStage, maxStage);
            // the room's own reason was written for the hours locked at the start; say plainly which are left
            var locked = new System.Collections.Generic.List<string>();
            for (int i = 0; i < stages.Length; i++) if (!IsAllowed(i)) locked.Add(StageName(i));
            if (locked.Count == 0) lockedReason = "";
            else
            {
                string names = locked.Count == 1 ? locked[0]
                    : string.Join(", ", locked.GetRange(0, locked.Count - 1)) + " and " + locked[locked.Count - 1];
                lockedReason = names + (locked.Count == 1 ? " does not" : " do not") + " reach this room";
            }
        }

        public void SnapToTarget()
        {
            time = stage;
            Apply();
        }

        void Update()
        {
            if (inputEnabled)
            {
                if (GameInput.SunPrev) SetStage(stage - 1);
                if (GameInput.SunNext) SetStage(stage + 1);
            }

            if (Mathf.Abs(time - stage) < 0.002f)
                time = stage;
            else
                time = Mathf.Lerp(time, stage, 1f - Mathf.Exp(-turnSharpness * Time.deltaTime));
            Apply();
        }

        /// <summary>Light direction at a (possibly fractional) time of day.</summary>
        public Vector3 DirectionAt(float t)
        {
            Vector2 s = Sample(stages, t);
            return new Vector3(s.x, -s.y, 1f).normalized;
        }

        void Apply()
        {
            current = DirectionAt(time);
            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.LookRotation(current, Vector3.up);
                sunLight.color = Sample(lightColors, time);
                sunLight.intensity = Sample(lightIntensities, time);
            }
            Color ambient = Sample(ambientColors, time);
            RenderSettings.ambientLight = ambient;
            Color sky = Sample(skyColors, time);
            foreach (var cam in skyCameras)
                if (cam != null) cam.backgroundColor = sky;
            if (fillLight != null)
            {
                fillLight.color = Color.Lerp(sky, Color.white, 0.45f);
                fillLight.intensity = fillIntensity;
            }
            // a faint haze of the sky's colour in the air
            RenderSettings.fogColor = Color.Lerp(sky, ambient, 0.3f);
        }

        static void Segment(int count, float t, out int i, out float f)
        {
            t = Mathf.Clamp(t, 0f, count - 1);
            i = Mathf.Min(Mathf.FloorToInt(t), count - 2);
            f = t - i;
        }

        static Vector2 Sample(Vector2[] a, float t)
        {
            if (a.Length == 1) return a[0];
            Segment(a.Length, t, out int i, out float f);
            return Vector2.Lerp(a[i], a[i + 1], f);
        }

        static Color Sample(Color[] a, float t)
        {
            if (a.Length == 1) return a[0];
            Segment(a.Length, t, out int i, out float f);
            return Color.Lerp(a[i], a[i + 1], f);
        }

        static float Sample(float[] a, float t)
        {
            if (a.Length == 1) return a[0];
            Segment(a.Length, t, out int i, out float f);
            return Mathf.Lerp(a[i], a[i + 1], f);
        }
    }
}
