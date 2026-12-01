using System.Collections.Generic;
using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// Put this on every box-shaped part of a piece of furniture. The box is invisible: the furniture you see is
    /// a modelled mesh (rounded corners, turned legs, cloth) that sits inside the boxes. The part's shadow on the
    /// wall is the convex hull of the model's own points that lie inside this box, so a round leg throws a round
    /// shadow and the gaps between parts stay open. Non-convex furniture = several casters.
    /// Parts with no model inside (or an unreadable mesh) fall back to the box's eight corners.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class ShadowCaster : MonoBehaviour
    {
        [Tooltip("Solid shadows can be stood on. Ropes and cords cast shadows you can only see (or grab).")]
        public bool solid = true;

        /// <summary>How far outside its box a model point may stick and still belong to this part (metres).</summary>
        const float Pad = 0.03f;
        /// <summary>Model points closer than this are merged (metres), to keep the hull cheap.</summary>
        const float Grid = 0.025f;

        Bounds localBounds;
        bool hasBounds;
        Vector3[] shape; // model points inside the box, in this transform's local space

        void Awake() => CacheBounds();

        void CacheBounds()
        {
            var mf = GetComponent<MeshFilter>();
            localBounds = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            hasBounds = true;
        }

        public void GetWorldCorners(Vector3[] corners)
        {
            if (!hasBounds) CacheBounds();
            Vector3 c = localBounds.center, e = localBounds.extents;
            int i = 0;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
                corners[i++] = transform.TransformPoint(c + new Vector3(e.x * x, e.y * y, e.z * z));
        }

        /// <summary>The points whose shadow is this part's shadow, in world space.</summary>
        public void GetWorldPoints(List<Vector3> into)
        {
            if (shape == null) BuildShape();
            into.Clear();
            var m = transform.localToWorldMatrix;
            foreach (var p in shape) into.Add(m.MultiplyPoint3x4(p));
        }

        /// <summary>Forget the cached model points (call if the model under this part was swapped).</summary>
        public void RebuildShape() => shape = null;

        void BuildShape()
        {
            if (!hasBounds) CacheBounds();
            var points = new List<Vector3>();
            var seen = new HashSet<Vector3Int>();
            Transform root = transform.parent;
            Vector3 s = transform.lossyScale;
            var scale = new Vector3(Mathf.Max(1e-4f, Mathf.Abs(s.x)), Mathf.Max(1e-4f, Mathf.Abs(s.y)), Mathf.Max(1e-4f, Mathf.Abs(s.z)));
            // A cord is a thin straight box: its shadow is a line from end to end. The painted models do not always
            // run their cords the whole way (a gap would open between a plank and its cords), so cords keep the box.
            Vector3 size = Vector3.Scale(localBounds.size, scale);
            bool thin = (size.x < 0.1f ? 1 : 0) + (size.y < 0.1f ? 1 : 0) + (size.z < 0.1f ? 1 : 0) >= 2;
            if (root != null && !thin)
            {
                var box = localBounds;
                box.Expand(new Vector3(2 * Pad / scale.x, 2 * Pad / scale.y, 2 * Pad / scale.z));
                var toLocal = transform.worldToLocalMatrix;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.gameObject == gameObject || mf.GetComponent<ShadowCaster>() != null) continue;
                    if (mf.GetComponentInParent<ClothHandle>() != null) continue; // the grab handle hangs in front; no shadow
                    var mr = mf.GetComponent<MeshRenderer>();
                    var mesh = mf.sharedMesh;
                    if (mr == null || !mr.enabled || mesh == null || !mesh.isReadable) continue;
                    var m = toLocal * mf.transform.localToWorldMatrix;
                    foreach (var v in mesh.vertices)
                    {
                        var p = m.MultiplyPoint3x4(v);
                        if (!box.Contains(p)) continue;
                        var key = new Vector3Int(Mathf.RoundToInt(p.x * scale.x / Grid), Mathf.RoundToInt(p.y * scale.y / Grid),
                            Mathf.RoundToInt(p.z * scale.z / Grid));
                        if (seen.Add(key)) points.Add(p);
                    }
                }
            }
            if (points.Count < 4)
            {
                if (!thin) Debug.Log($"[Shadow] {(transform.parent ? transform.parent.name + "/" : "")}{name}: no model inside, the shadow is the box");
                points.Clear();
                Vector3 c = localBounds.center, e = localBounds.extents;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                    points.Add(c + new Vector3(e.x * x, e.y * y, e.z * z));
            }
            shape = points.ToArray();
        }
    }
}
