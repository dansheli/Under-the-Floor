#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

namespace UnderTheFloor.WorldRooms.Editor
{
    /// <summary>
    /// Editor utility for generating room-related ScriptableObject assets.
    /// Use from menu: Tools > Under The Floor > Generate Room Assets
    /// </summary>
    public static class RoomAssetsGenerator
    {
        private const string GameDataPath = "Assets/GameData/Rooms";
        private const string DefinitionsPath = "Assets/GameData/Rooms/Definitions";
        private const string PrefabsPath = "Assets/Prefabs/Rooms";

        [MenuItem("Tools/Under The Floor/Generate Room Assets")]
        public static void GenerateAllRoomAssets()
        {
            EnsureDirectoriesExist();

            // Generate Room Definitions
            RoomDefinition layer1Room = GenerateRoomDefinition(
                "L1_SmallSoilRoom",
                "Soft Soil Pocket",
                1, 1,
                1.0f,
                new Vector3(6f, 4f, 6f),
                5f, 10f,
                "Room_Layer1_SmallSoilRoom"
            );

            RoomDefinition layer2Room = GenerateRoomDefinition(
                "L2_MediumSoilRoom",
                "Compact Hard-Soil Cave",
                2, 2,
                1.0f,
                new Vector3(8f, 4f, 8f),
                7f, 12f,
                "Room_Layer2_MediumSoilRoom"
            );

            // Generate Layer Room Configs
            LayerRoomConfig layer1Config = GenerateLayerRoomConfig(
                1,
                0f, 15f,
                0.3f,
                new[] { layer1Room }
            );

            LayerRoomConfig layer2Config = GenerateLayerRoomConfig(
                2,
                15f, 35f,
                0.35f,
                new[] { layer2Room }
            );

            // Generate Rooms Database
            GenerateRoomsDatabase(new[] { layer1Config, layer2Config });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[RoomAssetsGenerator] Room assets generated successfully!");
            EditorUtility.DisplayDialog("Room Assets Generated",
                "Created all room ScriptableObject assets:\n\n" +
                "Room Definitions:\n" +
                "- L1_SmallSoilRoom\n" +
                "- L2_MediumSoilRoom\n\n" +
                "Layer Configs:\n" +
                "- Layer1Rooms\n" +
                "- Layer2Rooms\n\n" +
                "Database:\n" +
                "- RoomsDatabase\n\n" +
                "Located in: Assets/GameData/Rooms/",
                "OK");
        }

        private static void EnsureDirectoriesExist()
        {
            CreateFolderIfNeeded("Assets", "GameData");
            CreateFolderIfNeeded("Assets/GameData", "Rooms");
            CreateFolderIfNeeded("Assets/GameData/Rooms", "Definitions");
        }

        private static void CreateFolderIfNeeded(string parentPath, string folderName)
        {
            string fullPath = $"{parentPath}/{folderName}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parentPath, folderName);
            }
        }

        private static RoomDefinition GenerateRoomDefinition(
            string roomId,
            string displayName,
            int minLayer,
            int maxLayer,
            float spawnWeight,
            Vector3 sizeApproximation,
            float minRadius,
            float maxRadius,
            string prefabName)
        {
            string assetPath = $"{DefinitionsPath}/{roomId}.asset";

            // Check if asset already exists
            RoomDefinition existing = AssetDatabase.LoadAssetAtPath<RoomDefinition>(assetPath);
            if (existing != null)
            {
                Debug.Log($"[RoomAssetsGenerator] Updating existing room definition: {roomId}");
                existing.roomId = roomId;
                existing.displayName = displayName;
                existing.minLayerIndex = minLayer;
                existing.maxLayerIndex = maxLayer;
                existing.spawnWeight = spawnWeight;
                existing.sizeApproximation = sizeApproximation;
                existing.preferredMinRadiusFromShaft = minRadius;
                existing.preferredMaxRadiusFromShaft = maxRadius;
                existing.allowMultipleInstancesPerLayer = false;

                // Try to find and assign prefab
                AssignPrefabToDefinition(existing, prefabName);

                EditorUtility.SetDirty(existing);
                return existing;
            }

            // Create new asset
            RoomDefinition roomDef = ScriptableObject.CreateInstance<RoomDefinition>();
            roomDef.roomId = roomId;
            roomDef.displayName = displayName;
            roomDef.minLayerIndex = minLayer;
            roomDef.maxLayerIndex = maxLayer;
            roomDef.spawnWeight = spawnWeight;
            roomDef.sizeApproximation = sizeApproximation;
            roomDef.preferredMinRadiusFromShaft = minRadius;
            roomDef.preferredMaxRadiusFromShaft = maxRadius;
            roomDef.allowMultipleInstancesPerLayer = false;

            // Try to find and assign prefab
            AssignPrefabToDefinition(roomDef, prefabName);

            AssetDatabase.CreateAsset(roomDef, assetPath);
            Debug.Log($"[RoomAssetsGenerator] Created room definition: {assetPath}");

            return roomDef;
        }

        private static void AssignPrefabToDefinition(RoomDefinition roomDef, string prefabName)
        {
            string prefabPath = $"{PrefabsPath}/{prefabName}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (prefab != null)
            {
                roomDef.roomPrefab = prefab;
                Debug.Log($"[RoomAssetsGenerator] Assigned prefab '{prefabName}' to room definition '{roomDef.roomId}'");
            }
            else
            {
                Debug.LogWarning($"[RoomAssetsGenerator] Prefab not found: {prefabPath}. " +
                    "Run 'Generate Room Prefabs' first, then run 'Generate Room Assets' again to link them.");
            }
        }

        private static LayerRoomConfig GenerateLayerRoomConfig(
            int layerIndex,
            float minDepth,
            float maxDepth,
            float roomsPer10Meters,
            RoomDefinition[] rooms)
        {
            string assetPath = $"{GameDataPath}/Layer{layerIndex}Rooms.asset";

            // Check if asset already exists
            LayerRoomConfig existing = AssetDatabase.LoadAssetAtPath<LayerRoomConfig>(assetPath);
            if (existing != null)
            {
                Debug.Log($"[RoomAssetsGenerator] Updating existing layer config: Layer {layerIndex}");
                existing.layerIndex = layerIndex;
                existing.minDepth = minDepth;
                existing.maxDepth = maxDepth;
                existing.roomsPer10Meters = roomsPer10Meters;

                existing.possibleRooms.Clear();
                foreach (var room in rooms)
                {
                    existing.possibleRooms.Add(new RoomSpawnEntry
                    {
                        roomDefinition = room,
                        weightOverride = 0f
                    });
                }

                EditorUtility.SetDirty(existing);
                return existing;
            }

            // Create new asset
            LayerRoomConfig config = ScriptableObject.CreateInstance<LayerRoomConfig>();
            config.layerIndex = layerIndex;
            config.minDepth = minDepth;
            config.maxDepth = maxDepth;
            config.roomsPer10Meters = roomsPer10Meters;

            config.possibleRooms = new System.Collections.Generic.List<RoomSpawnEntry>();
            foreach (var room in rooms)
            {
                config.possibleRooms.Add(new RoomSpawnEntry
                {
                    roomDefinition = room,
                    weightOverride = 0f
                });
            }

            AssetDatabase.CreateAsset(config, assetPath);
            Debug.Log($"[RoomAssetsGenerator] Created layer config: {assetPath}");

            return config;
        }

        private static void GenerateRoomsDatabase(LayerRoomConfig[] configs)
        {
            string assetPath = $"{GameDataPath}/RoomsDatabase.asset";

            // Check if asset already exists
            RoomsDatabase existing = AssetDatabase.LoadAssetAtPath<RoomsDatabase>(assetPath);
            if (existing != null)
            {
                Debug.Log("[RoomAssetsGenerator] Updating existing RoomsDatabase");
                existing.layerConfigs.Clear();
                existing.layerConfigs.AddRange(configs);
                EditorUtility.SetDirty(existing);
                return;
            }

            // Create new asset
            RoomsDatabase database = ScriptableObject.CreateInstance<RoomsDatabase>();
            database.layerConfigs = new System.Collections.Generic.List<LayerRoomConfig>(configs);

            AssetDatabase.CreateAsset(database, assetPath);
            Debug.Log($"[RoomAssetsGenerator] Created RoomsDatabase: {assetPath}");
        }

        [MenuItem("Tools/Under The Floor/Generate Room Assets", true)]
        private static bool ValidateGenerateRoomAssets()
        {
            return !Application.isPlaying;
        }

        [MenuItem("Tools/Under The Floor/Setup Complete Room System")]
        public static void SetupCompleteRoomSystem()
        {
            // Step 1: Generate prefabs
            RoomPrefabGenerator.GenerateAllRoomPrefabs();

            // Step 2: Generate ScriptableObject assets
            GenerateAllRoomAssets();

            Debug.Log("[RoomAssetsGenerator] Complete room system setup finished!");
        }
    }
}
#endif
