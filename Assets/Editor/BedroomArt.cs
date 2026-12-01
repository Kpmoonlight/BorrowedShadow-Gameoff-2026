using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorrowedShadow.EditorTools
{
    // Art is scoped to Room 01. The same pass is used on the authored scene and on a full rebuild.
    public static class BedroomArt
    {
        const string ScenePath = "Assets/Scenes/Room01.unity";
        const string Materials = "Assets/Materials/Bedroom";
        const int SceneryLayer = 8;

        [MenuItem("Borrowed Shadow/Apply bedroom art to Room 01")]
        public static void UpdateRoom()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Apply(Object.FindAnyObjectByType<GameController>());
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void BuildBedroomPlayer()
        {
            UpdateRoom();
            PrototypeBuilder.BuildWindows();
        }

        static Material Paint(string name, Color color, string texture = null, float grain = 0.2f, string shaderName = "BorrowedShadow/Bedroom Paint")
        {
            if (!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder("Assets/Materials", "Bedroom");
            string path = Materials + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find(shaderName));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_MainTex")) mat.mainTexture = texture == null ? null :
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + texture + ".png");
            if (mat.HasProperty("_Grain")) mat.SetFloat("_Grain", grain);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Color Pigment(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }

        static GameObject Part(Transform group, string name, PrimitiveType shape, Vector3 pos, Vector3 size, Material mat)
        {
            return RoomArt.Part(group, name, shape, pos, size, mat);
        }

        static Transform Group(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing) Object.DestroyImmediate(existing.gameObject);
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        public static void Apply(GameController game)
        {
            var room = game.roomRoot;
            // Walls, stage frame, palette, light and camera are shared with every room (RoomArt).
            var k = RoomArt.Shell(game, new RoomArt.Style(), "Bedroom furnishings");
            var decor = k.decor;
            Material oak = k.oak, walnut = k.walnut, blue = k.blue, linen = k.linen, quilt = k.quilt,
                     sage = k.sage, brass = k.brass, rust = k.rust, sky = k.sky;
            room.Find("Shelf").localPosition = new Vector3(2.35f,0,-3.30f);
            room.Find("Table").localPosition = new Vector3(-1.65f,0,-4.25f);

            void Box(string name, float x,float y,float z,float w,float h,float d,Material mat) =>
                Part(decor,name,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(w,h,d),mat);
            void Oval(string name, float x,float y,float z,float w,float h,float d,Material mat) =>
                Part(decor,name,PrimitiveType.Sphere,new Vector3(x,y,z),new Vector3(w,h,d),mat);
            // A window and writing desk occupy the added left bay, outside the furniture drag area.
            // The bay starts at the pilaster (x = -8.36); everything here stays left of it.
            const float L = -0.39f;
            Vector3 window = new Vector3(-9.30f + L, 3.79f, -0.09f);
            FurnitureModels.WindowPart(decor, "Reading window frame", "Casement", window, Vector3.one, 0);
            FurnitureModels.WindowPart(decor, "Linen curtains", "GatheredLinen", window, Vector3.one, 0);
            Part(decor, "Cloud view", PrimitiveType.Quad, window + Vector3.back * 0.10f, new Vector3(2.14f, 3.56f, 1), sky);
            Box("Writing desk",-9.34f+L,1.39f,-1.85f,2.58f,0.16f,1.14f,oak);
            Box("Drawer apron",-9.34f+L,1.16f,-1.84f,2.38f,0.30f,1.0f,walnut);
            Oval("Drawer pull",-9.34f+L,1.17f,-2.37f,0.13f,0.13f,0.10f,brass);
            foreach (float x in new[]{-10.42f+L,-8.26f+L})
                foreach (float z in new[]{-2.29f,-1.41f})
                    Box("Desk leg",x,0.54f,z,0.12f,1.08f,0.12f,walnut);
            Oval("Stool cushion",-9.20f+L,0.72f,-3.08f,0.91f,0.22f,0.78f,blue);
            foreach (float x in new[]{-9.47f+L,-8.93f+L})
                foreach (float z in new[]{-3.30f,-2.87f})
                    Box("Stool leg",x,0.32f,z,0.09f,0.65f,0.09f,oak);
            for (int page=-1;page<=1;page+=2)
            {
                var leaf = Part(decor,"Open journal",PrimitiveType.Cube,new Vector3(-9.23f+page*0.21f+L,1.51f,-1.99f),
                                new Vector3(0.42f,0.06f,0.55f),linen);
                leaf.transform.localRotation=Quaternion.Euler(0,-9,page*6);
            }
            // The bedside cabinet stands clear of the pilaster, in the bay, so it never owes the stage a shadow.
            Box("Bedside cabinet",9.60f,0.69f,-1.15f,1.27f,1.38f,1.14f,blue);
            Box("Cabinet top",9.60f,1.42f,-1.15f,1.34f,0.12f,1.20f,oak);
            Box("A closed book",9.78f,1.52f,-1.33f,0.58f,0.08f,0.45f,rust);
            Oval("Lamp base",9.33f,1.56f,-0.93f,0.40f,0.17f,0.40f,brass);
            Box("Lamp stem",9.33f,1.84f,-0.93f,0.055f,0.54f,0.055f,brass);
            Part(decor,"Linen lampshade",PrimitiveType.Cylinder,new Vector3(9.33f,2.12f,-0.93f),new Vector3(0.54f,0.19f,0.54f),linen);

            Part(decor,"Drawer front",PrimitiveType.Cube,new Vector3(9.60f,1.03f,-1.733f),new Vector3(1.09f,0.43f,0.045f),blue);
            Part(decor,"Drawer handle",PrimitiveType.Sphere,new Vector3(9.60f,1.03f,-1.77f),new Vector3(0.16f,0.082f,0.07f),brass);
            Part(decor,"Journal ribbon",PrimitiveType.Cube,new Vector3(-9.1f+L,1.56f,-2.22f),new Vector3(0.039f,0.018f,0.22f),rust);
            Part(decor,"Stoneware mug",PrimitiveType.Cylinder,new Vector3(-8.57f+L,1.61f,-1.8f),new Vector3(0.22f,0.13f,0.22f),sage);
            Part(decor,"Tea",PrimitiveType.Cylinder,new Vector3(-8.57f+L,1.746f,-1.8f),new Vector3(0.177f,0.006f,0.177f),walnut);
            Part(decor,"Terracotta pot",PrimitiveType.Cylinder,new Vector3(-10.22f+L,1.67f,-1.7f),new Vector3(0.41f,0.19f,0.41f),rust);
            Part(decor,"Plant stem",PrimitiveType.Cube,new Vector3(-10.22f+L,2.13f,-1.7f),new Vector3(0.034f,0.64f,0.034f),sage);
            Part(decor,"Plant leaf",PrimitiveType.Sphere,new Vector3(-10.08f+L,1.99f,-1.7f),new Vector3(0.38f,0.12f,0.15f),sage).transform.localRotation = Quaternion.Euler(0,0,27f);
            Part(decor,"Plant leaf",PrimitiveType.Sphere,new Vector3(-10.36f+L,2.095f,-1.7f),new Vector3(0.38f,0.12f,0.15f),sage).transform.localRotation = Quaternion.Euler(0,0,-27f);
            Part(decor,"Plant leaf",PrimitiveType.Sphere,new Vector3(-10.08f+L,2.2f,-1.7f),new Vector3(0.38f,0.12f,0.15f),sage).transform.localRotation = Quaternion.Euler(0,0,27f);
            Part(decor,"Plant leaf",PrimitiveType.Sphere,new Vector3(-10.36f+L,2.305f,-1.7f),new Vector3(0.38f,0.12f,0.15f),sage).transform.localRotation = Quaternion.Euler(0,0,-27f);
            Part(decor,"Plant leaf",PrimitiveType.Sphere,new Vector3(-10.08f+L,2.41f,-1.7f),new Vector3(0.38f,0.12f,0.15f),sage).transform.localRotation = Quaternion.Euler(0,0,27f);
            Part(decor,"Framed landscape",PrimitiveType.Cube,new Vector3(9.60f,4.87f,-0.1f),new Vector3(1.5f,1.9f,0.13f),walnut);
            Part(decor,"Picture mount",PrimitiveType.Cube,new Vector3(9.60f,4.87f,-0.175f),new Vector3(1.35f,1.74f,0.02f),linen);
            // A pressed sprig, not a landscape: a blue picture on the wall looked like another window.
            Part(decor,"Sprig stem",PrimitiveType.Cube,new Vector3(9.60f,4.80f,-0.19f),new Vector3(0.028f,1.05f,0.01f),walnut);
            for (int leaf=0; leaf<5; leaf++)
            {
                float side = leaf%2==0 ? 1 : -1;
                float y = 4.42f + leaf*0.19f;
                var l = Part(decor,"Sprig leaf",PrimitiveType.Sphere,new Vector3(9.60f+side*0.13f,y,-0.19f),
                             new Vector3(0.27f-leaf*0.025f,0.105f,0.01f),sage);
                l.transform.localRotation = Quaternion.Euler(0,0,side*32f);
            }
            Part(decor,"Sprig bud",PrimitiveType.Sphere,new Vector3(9.60f,5.39f,-0.19f),new Vector3(0.12f,0.15f,0.01f),rust);

            game.sun.stage = 1;
            EditorUtility.SetDirty(game.sun);
        }
    }
}
