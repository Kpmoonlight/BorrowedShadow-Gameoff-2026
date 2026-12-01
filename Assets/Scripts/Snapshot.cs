using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorrowedShadow
{
    /// <summary>
    /// Screenshots for the auto-demo. In a normal window it grabs the screen (UI included);
    /// in a windowless run (-batchmode with graphics) it renders the cameras off-screen instead (no UI),
    /// so the 3D look can be checked without a window popping up.
    /// </summary>
    public static class Snapshot
    {
        public static bool CanRenderOffscreen =>
            Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public static void RenderCamerasToPng(string path, int w = 1600, int h = 900)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var cams = Camera.allCameras;
            System.Array.Sort(cams, (a, b) => a.depth.CompareTo(b.depth));
            foreach (var cam in cams)
            {
                var prev = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prev;
            }
            var prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
