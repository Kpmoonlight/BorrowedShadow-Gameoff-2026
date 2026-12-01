using System;
using System.Collections;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Something in the 3D room that moves when triggered (a plank lowering, a door swinging open...).
    /// Anything it moves that has ShadowCasters changes the shadow world automatically.
    /// </summary>
    public class Mechanism : MonoBehaviour
    {
        [Serializable]
        public class Motion
        {
            public Transform target;
            public Vector3 toLocalPosition;
            public Vector3 toLocalEuler;
            public bool animateScale;
            public Vector3 toLocalScale = Vector3.one;
            public float delay;
            public float duration = 1f;
        }

        public Motion[] motions = new Motion[0];

        [Header("Light: change which times of day reach the room (-1 = leave as is)")]
        public SunController sun;
        public int unlockMinStage = -1;
        public int unlockMaxStage = -1;

        public bool Triggered { get; private set; }
        public bool Finished { get; private set; }

        public float Duration
        {
            get
            {
                float d = 0f;
                foreach (var m in motions) d = Mathf.Max(d, m.delay + m.duration);
                return d;
            }
        }

        public void Trigger()
        {
            if (Triggered) return;
            Triggered = true;
            if (sun != null && (unlockMinStage >= 0 || unlockMaxStage >= 0))
                sun.SetAllowedRange(unlockMinStage >= 0 ? unlockMinStage : sun.minStage,
                                    unlockMaxStage >= 0 ? unlockMaxStage : sun.maxStage);
            StartCoroutine(Play());
        }

        IEnumerator Play()
        {
            int n = motions.Length;
            var fromPos = new Vector3[n];
            var fromRot = new Quaternion[n];
            var fromScale = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                fromPos[i] = motions[i].target.localPosition;
                fromRot[i] = motions[i].target.localRotation;
                fromScale[i] = motions[i].target.localScale;
            }

            float total = Duration, t = 0f;
            while (true)
            {
                t += Time.deltaTime;
                for (int i = 0; i < n; i++)
                {
                    var m = motions[i];
                    float k = Mathf.Clamp01((t - m.delay) / Mathf.Max(0.0001f, m.duration));
                    k = k * k * (3f - 2f * k);
                    m.target.localPosition = Vector3.LerpUnclamped(fromPos[i], m.toLocalPosition, k);
                    m.target.localRotation = Quaternion.Slerp(fromRot[i], Quaternion.Euler(m.toLocalEuler), k);
                    if (m.animateScale) m.target.localScale = Vector3.LerpUnclamped(fromScale[i], m.toLocalScale, k);
                }
                if (t >= total) break;
                yield return null;
            }
            Finished = true;
        }
    }
}
