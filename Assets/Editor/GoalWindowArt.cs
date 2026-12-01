using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BorrowedShadow.EditorTools
{
    public static class GoalWindowArt
    {
        static string[] Rooms => PrototypeBuilder.RoomPaths;

        /// <summary>Upgrade the goal window in every room (and re-run the Room 01 bedroom pass) without regenerating scenes.</summary>
        [MenuItem("Borrowed Shadow/Re-apply room art to all rooms")]
        public static void PatchScenes()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var path in Rooms)
            {
                var scene = EditorSceneManager.OpenScene(path);
                var game = Object.FindAnyObjectByType<GameController>();
                Apply(game);
                if (path == Rooms[0]) BedroomArt.Apply(game);
                else RoomFurnishings.Apply(game, scene.name);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[BUILD] Shadow fold applied in " + path);
            }
            AssetDatabase.SaveAssets();
        }

        public static void PatchScenesAndBuild()
        {
            PatchScenes();
            PrototypeBuilder.BuildWindows();
        }

        public static void Apply(GameController game)
        {
            // since 2026-12-02: a door cut into the wallpaper with a doorstep (GoalDoor); the old corner (GoalBeacon) goes
            var root = game.windowGlass.transform.parent;
            var old = root.GetComponent<GoalBeacon>();
            if (old) Object.DestroyImmediate(old);
            var door = root.GetComponent<GoalDoor>();
            if (!door) door = root.gameObject.AddComponent<GoalDoor>();
            door.game = game;
            door.shadowWall = Object.FindAnyObjectByType<ShadowWall>();
            EditorUtility.SetDirty(door);
        }
    }
}
