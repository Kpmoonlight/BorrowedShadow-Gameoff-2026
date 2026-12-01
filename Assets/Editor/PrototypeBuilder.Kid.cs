using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BorrowedShadow.EditorTools
{
    /// <summary>
    /// The shadow kid: the artist's idle / walk frames plus the face laid over them.
    /// Frames, face parts and kid.json come from Tools/make_shadow_kid.py.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string KidDir = "Assets/Art/Characters/ShadowKid";
        const float KidFeet = 0.45f; // the player's centre sits this far above its feet

        [Serializable] class KidHead { public float x, y, r; }

        [Serializable]
        class KidFace
        {
            public float[] nearEye, farEye, eyeSize;
            public float farEyeWidth;
        }

        [Serializable]
        class KidData
        {
            public float pixelsPerUnit;
            public float[] pivot;
            public string[] frames;
            public int idleCount, walkCount;
            public KidHead[] heads;
            public KidFace face;
        }

        static readonly Dictionary<string, Sprite> kidSprites = new Dictionary<string, Sprite>();

        /// <summary>Builds the kid under <paramref name="parent"/> (its centre, feet 0.45 below).</summary>
        static ShadowKidAnimator DressShadowSpirit(Transform parent, Mats m)
        {
            var data = JsonUtility.FromJson<KidData>(File.ReadAllText(KidDir + "/kid.json"));
            var pivot = new Vector2(data.pivot[0], data.pivot[1]);
            int layer = parent.gameObject.layer;

            var anim = parent.gameObject.AddComponent<ShadowKidAnimator>();

            var bodyGo = new GameObject("Body") { layer = layer };
            bodyGo.transform.SetParent(parent, false);
            bodyGo.transform.localPosition = new Vector3(0f, -KidFeet, 0f);
            anim.body = bodyGo.AddComponent<SpriteRenderer>();
            anim.body.sortingOrder = 1;

            var idle = new List<Sprite>();
            var walk = new List<Sprite>();
            var idleHeads = new List<Vector3>();
            var walkHeads = new List<Vector3>();
            for (int i = 0; i < data.frames.Length; i++)
            {
                var sprite = KidSprite(data.frames[i], data.pixelsPerUnit, pivot);
                var h = data.heads[i];
                var head = new Vector3(h.x, h.y, h.r);
                if (i < data.idleCount) { idle.Add(sprite); idleHeads.Add(head); }
                else { walk.Add(sprite); walkHeads.Add(head); }
            }
            anim.idleFrames = idle.ToArray();
            anim.walkFrames = walk.ToArray();
            anim.idleHeads = idleHeads.ToArray();
            anim.walkHeads = walkHeads.ToArray();
            anim.body.sprite = anim.idleFrames[0];

            var f = data.face;
            anim.nearEyePos = new Vector2(f.nearEye[0], f.nearEye[1]);
            anim.farEyePos = new Vector2(f.farEye[0], f.farEye[1]);
            anim.eyeSize = new Vector2(f.eyeSize[0], f.eyeSize[1]);
            anim.farEyeWidth = f.farEyeWidth;

            var centre = new Vector2(0.5f, 0.5f);
            anim.eyeOpen = KidSprite("kid_eye.png", 96f, centre);
            anim.eyeDrowsy = KidSprite("kid_eye_drowsy.png", 96f, centre);
            anim.eyeHappy = KidSprite("kid_eye_happy.png", 96f, centre);
            anim.nearEye = Part("EyeNear", anim.eyeOpen, 2);
            anim.farEye = Part("EyeFar", anim.eyeOpen, 2);
            return anim;

            SpriteRenderer Part(string name, Sprite sprite, int order)
            {
                var go = new GameObject(name) { layer = layer };
                go.transform.SetParent(bodyGo.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = order;
                return sr;
            }
        }

        /// <summary>Imports a kid texture as a sprite (once per editor session) and loads it.</summary>
        static Sprite KidSprite(string file, float pixelsPerUnit, Vector2 pivot)
        {
            string path = KidDir + "/" + file;
            if (kidSprites.TryGetValue(path, out var cached) && cached != null) return cached;

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool changed = importer.textureType != TextureImporterType.Sprite
                || importer.spriteImportMode != SpriteImportMode.Single
                || settings.spriteAlignment != (int)SpriteAlignment.Custom
                || (settings.spritePivot - pivot).sqrMagnitude > 1e-8f
                || Mathf.Abs(settings.spritePixelsPerUnit - pixelsPerUnit) > 1e-3f
                || settings.spriteMeshType != SpriteMeshType.FullRect
                || !importer.mipmapEnabled
                || importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (changed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                settings.spritePixelsPerUnit = pixelsPerUnit;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.mipmapEnabled = true;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new Exception("Could not load kid sprite " + path);
            kidSprites[path] = sprite;
            return sprite;
        }
    }
}
