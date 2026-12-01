using UnityEngine;

namespace BorrowedShadow.EditorTools
{
    /// <summary>
    /// Rooms 15..19, added 2026-12-01 before Home (now Room 20). Two new ideas, built only from existing parts:
    /// the folding screen stands deep in the room, so its shadow walks across the wall as the hours change (tall
    /// and far to one side at dawn and dusk, short and in place at noon); and a chain of three ropes.
    /// Geometry by the box approximation (Tools: scratch geo.py); every solution is played by AutoDemo.
    /// Screen at z -4.6: dawn/dusk top ~3.13 shifted +-3.08, morning/afternoon ~2.34 shifted +-1.54, noon ~1.46.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>
        /// Builds rooms 15..20 (20 is Home, moved from 15) and the 20-room menu, then the player.
        /// Batch: -executeMethod BorrowedShadow.EditorTools.PrototypeBuilder.AddRooms15To20AndBuild
        /// </summary>
        public static void AddRooms15To20AndBuild()
        {
            var m = LoadMats();
            FurnitureModels.Begin(ModelMaterials());
            BuildRooms15To20(m);
            BuildMenu(m);
            var paths = AllScenes();
            var scenes = new UnityEditor.EditorBuildSettingsScene[paths.Length];
            for (int i = 0; i < paths.Length; i++) scenes[i] = new UnityEditor.EditorBuildSettingsScene(paths[i], true);
            UnityEditor.EditorBuildSettings.scenes = scenes;
            UnityEditor.AssetDatabase.SaveAssets();
            ExportLayout();
            BuildWindows();
        }

        static void BuildRooms15To20(Mats m)
        {
            BuildRoom15(m); BuildRoom16(m); BuildRoom17(m); BuildRoom18(m); BuildRoom19(m); BuildRoom20(m);
        }

    }
}
