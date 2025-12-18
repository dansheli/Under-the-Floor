#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

namespace UnderTheFloor.WorldRooms.Editor
{
    /// <summary>
    /// Editor utility for generating simple room prefabs with entrance openings.
    /// Use from menu: Tools > Under The Floor > Generate Room Prefabs
    /// </summary>
    public static class RoomPrefabGenerator
    {
        private const string PrefabsPath = "Assets/Prefabs/Rooms";
        private const string MaterialsPath = "Assets/Materials";

        // Entrance opening dimensions (larger for player movement)
        private const float EntranceWidth = 4.5f;
        private const float EntranceHeight = 4f;

        [MenuItem("Tools/Under The Floor/Generate Room Prefabs")]
        public static void GenerateAllRoomPrefabs()
        {
            EnsureDirectoriesExist();

            // Get or create materials
            Material soilMaterial = GetOrCreateSoilMaterial();

            // Generate Layer 1 room
            GenerateLayer1SmallSoilRoom(soilMaterial);

            // Generate Layer 2 room
            GenerateLayer2MediumSoilRoom(soilMaterial);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[RoomPrefabGenerator] Room prefabs generated successfully!");
            EditorUtility.DisplayDialog("Room Prefabs Generated",
                "Created:\n- Room_Layer1_SmallSoilRoom.prefab (with entrance)\n- Room_Layer2_MediumSoilRoom.prefab (with entrance)\n\nLocated in: Assets/Prefabs/Rooms/",
                "OK");
        }

        private static void EnsureDirectoriesExist()
        {
            if (!AssetDatabase.IsValidFolder(PrefabsPath))
            {
                string[] pathParts = PrefabsPath.Split('/');
                string currentPath = pathParts[0];
                for (int i = 1; i < pathParts.Length; i++)
                {
                    string newPath = currentPath + "/" + pathParts[i];
                    if (!AssetDatabase.IsValidFolder(newPath))
                    {
                        AssetDatabase.CreateFolder(currentPath, pathParts[i]);
                    }
                    currentPath = newPath;
                }
            }
        }

        private static Material GetOrCreateSoilMaterial()
        {
            // Try to find existing Diggable_Dirt material
            string[] guids = AssetDatabase.FindAssets("Diggable_Dirt t:Material");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null)
                {
                    Debug.Log($"[RoomPrefabGenerator] Using existing material: {path}");
                    return mat;
                }
            }

            // Create a new simple soil material
            string matPath = $"{MaterialsPath}/Room_Soil.mat";
            Material existingMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existingMat != null)
            {
                return existingMat;
            }

            // Create new material using URP Lit shader
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = Shader.Find("Standard");
            }

            Material soilMaterial = new Material(urpLit);
            soilMaterial.name = "Room_Soil";
            soilMaterial.SetColor("_BaseColor", new Color(0.45f, 0.30f, 0.15f, 1f));
            soilMaterial.SetFloat("_Smoothness", 0.1f);

            AssetDatabase.CreateAsset(soilMaterial, matPath);
            Debug.Log($"[RoomPrefabGenerator] Created new soil material: {matPath}");

            return soilMaterial;
        }

        private static void GenerateLayer1SmallSoilRoom(Material material)
        {
            string prefabPath = $"{PrefabsPath}/Room_Layer1_SmallSoilRoom.prefab";

            // Create root GameObject
            GameObject roomRoot = new GameObject("Room_Layer1_SmallSoilRoom");

            // Room dimensions: 6x4x6 meters
            float width = 6f;
            float height = 4f;
            float depth = 6f;
            float wallThickness = 0.3f;

            // Create floor using Cube (visible from all sides)
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(roomRoot.transform);
            floor.transform.localPosition = new Vector3(0, -wallThickness / 2f, 0);
            floor.transform.localScale = new Vector3(width, wallThickness, depth);
            floor.GetComponent<Renderer>().sharedMaterial = material;

            // Create ceiling using Cube (visible from all sides)
            GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.name = "Ceiling";
            ceiling.transform.SetParent(roomRoot.transform);
            ceiling.transform.localPosition = new Vector3(0, height + wallThickness / 2f, 0);
            ceiling.transform.localScale = new Vector3(width, wallThickness, depth);
            ceiling.GetComponent<Renderer>().sharedMaterial = material;

            // North wall (positive Z) - back wall, solid, faces inward (-Z)
            GameObject northWall = CreateQuad("Wall_North", new Vector3(0, height / 2, depth / 2),
                new Vector3(width, height, 1), Quaternion.Euler(0, 0, 0), material, roomRoot.transform);
            AddBoxCollider(northWall, new Vector3(width, height, wallThickness));

            // South wall (negative Z) - ENTRANCE WALL with opening
            CreateWallWithOpening(roomRoot.transform, "Wall_South",
                new Vector3(0, 0, -depth / 2), // base position
                width, height, wallThickness,
                EntranceWidth, EntranceHeight,
                Quaternion.Euler(0, 0, 0), // faces outward (-Z)
                material);

            // East wall (positive X) - solid, faces inward (-X)
            GameObject eastWall = CreateQuad("Wall_East", new Vector3(width / 2, height / 2, 0),
                new Vector3(depth, height, 1), Quaternion.Euler(0, 90, 0), material, roomRoot.transform);
            AddBoxCollider(eastWall, new Vector3(wallThickness, height, depth));

            // West wall (negative X) - solid, faces inward (+X)
            GameObject westWall = CreateQuad("Wall_West", new Vector3(-width / 2, height / 2, 0),
                new Vector3(depth, height, 1), Quaternion.Euler(0, -90, 0), material, roomRoot.transform);
            AddBoxCollider(westWall, new Vector3(wallThickness, height, depth));

            // Add entrance frame for visual effect
            CreateEntranceFrame(roomRoot.transform, new Vector3(0, 0, -depth / 2),
                EntranceWidth, EntranceHeight, material);

            // Save as prefab
            SavePrefab(roomRoot, prefabPath);

            // Clean up scene object
            Object.DestroyImmediate(roomRoot);

            Debug.Log($"[RoomPrefabGenerator] Created Layer 1 room prefab: {prefabPath}");
        }

        private static void GenerateLayer2MediumSoilRoom(Material material)
        {
            string prefabPath = $"{PrefabsPath}/Room_Layer2_MediumSoilRoom.prefab";

            // Create root GameObject
            GameObject roomRoot = new GameObject("Room_Layer2_MediumSoilRoom");

            // Room dimensions: 8x4x8 meters
            float width = 8f;
            float height = 4f;
            float depth = 8f;
            float wallThickness = 0.3f;

            // Darker material for layer 2
            Material layer2Material = new Material(material);
            layer2Material.SetColor("_BaseColor", new Color(0.35f, 0.25f, 0.15f, 1f));

            // Create floor using Cube (visible from all sides)
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(roomRoot.transform);
            floor.transform.localPosition = new Vector3(0, -wallThickness / 2f, 0);
            floor.transform.localScale = new Vector3(width, wallThickness, depth);
            floor.GetComponent<Renderer>().sharedMaterial = layer2Material;

            // Create ceiling using Cube (visible from all sides)
            GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.name = "Ceiling";
            ceiling.transform.SetParent(roomRoot.transform);
            ceiling.transform.localPosition = new Vector3(0, height + wallThickness / 2f, 0);
            ceiling.transform.localScale = new Vector3(width, wallThickness, depth);
            ceiling.GetComponent<Renderer>().sharedMaterial = layer2Material;

            // North wall - back wall, solid, faces inward (-Z)
            GameObject northWall = CreateQuad("Wall_North", new Vector3(0, height / 2, depth / 2),
                new Vector3(width, height, 1), Quaternion.Euler(0, 0, 0), layer2Material, roomRoot.transform);
            AddBoxCollider(northWall, new Vector3(width, height, wallThickness));

            // South wall - ENTRANCE WALL with opening
            CreateWallWithOpening(roomRoot.transform, "Wall_South",
                new Vector3(0, 0, -depth / 2),
                width, height, wallThickness,
                EntranceWidth + 0.5f, EntranceHeight, // slightly larger entrance
                Quaternion.Euler(0, 0, 0),
                layer2Material);

            // East wall - solid, faces inward (-X)
            GameObject eastWall = CreateQuad("Wall_East", new Vector3(width / 2, height / 2, 0),
                new Vector3(depth, height, 1), Quaternion.Euler(0, 90, 0), layer2Material, roomRoot.transform);
            AddBoxCollider(eastWall, new Vector3(wallThickness, height, depth));

            // West wall - solid, faces inward (+X)
            GameObject westWall = CreateQuad("Wall_West", new Vector3(-width / 2, height / 2, 0),
                new Vector3(depth, height, 1), Quaternion.Euler(0, -90, 0), layer2Material, roomRoot.transform);
            AddBoxCollider(westWall, new Vector3(wallThickness, height, depth));

            // Add entrance frame
            CreateEntranceFrame(roomRoot.transform, new Vector3(0, 0, -depth / 2),
                EntranceWidth + 0.5f, EntranceHeight, layer2Material);

            // Add simple pillars for visual interest
            float pillarSize = 0.5f;
            float pillarHeight = height - 0.2f;
            CreatePillar("Pillar_NE", new Vector3(width / 2 - 1f, pillarHeight / 2, depth / 2 - 1f),
                new Vector3(pillarSize, pillarHeight, pillarSize), layer2Material, roomRoot.transform);
            CreatePillar("Pillar_NW", new Vector3(-width / 2 + 1f, pillarHeight / 2, depth / 2 - 1f),
                new Vector3(pillarSize, pillarHeight, pillarSize), layer2Material, roomRoot.transform);

            // Save as prefab
            SavePrefab(roomRoot, prefabPath);

            // Clean up
            Object.DestroyImmediate(layer2Material);
            Object.DestroyImmediate(roomRoot);

            Debug.Log($"[RoomPrefabGenerator] Created Layer 2 room prefab: {prefabPath}");
        }

        /// <summary>
        /// Creates a wall with a rectangular opening (for entrance)
        /// </summary>
        private static void CreateWallWithOpening(Transform parent, string baseName,
            Vector3 basePosition, float wallWidth, float wallHeight, float wallThickness,
            float openingWidth, float openingHeight, Quaternion rotation, Material material)
        {
            // Create container for wall pieces
            GameObject wallContainer = new GameObject(baseName);
            wallContainer.transform.SetParent(parent);
            wallContainer.transform.localPosition = basePosition;
            wallContainer.transform.localRotation = rotation;

            float sideWidth = (wallWidth - openingWidth) / 2f;
            float topHeight = wallHeight - openingHeight;

            // Left piece
            if (sideWidth > 0.1f)
            {
                GameObject left = GameObject.CreatePrimitive(PrimitiveType.Cube);
                left.name = "Wall_Left";
                left.transform.SetParent(wallContainer.transform);
                left.transform.localPosition = new Vector3(-(openingWidth + sideWidth) / 2f, wallHeight / 2f, 0);
                left.transform.localScale = new Vector3(sideWidth, wallHeight, wallThickness);
                left.GetComponent<Renderer>().sharedMaterial = material;
            }

            // Right piece
            if (sideWidth > 0.1f)
            {
                GameObject right = GameObject.CreatePrimitive(PrimitiveType.Cube);
                right.name = "Wall_Right";
                right.transform.SetParent(wallContainer.transform);
                right.transform.localPosition = new Vector3((openingWidth + sideWidth) / 2f, wallHeight / 2f, 0);
                right.transform.localScale = new Vector3(sideWidth, wallHeight, wallThickness);
                right.GetComponent<Renderer>().sharedMaterial = material;
            }

            // Top piece (above opening)
            if (topHeight > 0.1f)
            {
                GameObject top = GameObject.CreatePrimitive(PrimitiveType.Cube);
                top.name = "Wall_Top";
                top.transform.SetParent(wallContainer.transform);
                top.transform.localPosition = new Vector3(0, openingHeight + topHeight / 2f, 0);
                top.transform.localScale = new Vector3(openingWidth, topHeight, wallThickness);
                top.GetComponent<Renderer>().sharedMaterial = material;
            }
        }

        /// <summary>
        /// Creates a rough cave-like frame around the entrance that extends into the shaft
        /// to cover any edge gaps between the room and shaft wall opening.
        /// The frame is larger than the opening (5m x 4.5m) to fully mask transition.
        /// </summary>
        private static void CreateEntranceFrame(Transform parent, Vector3 position,
            float openingWidth, float openingHeight, Material material)
        {
            GameObject frameContainer = new GameObject("EntranceFrame");
            frameContainer.transform.SetParent(parent);
            frameContainer.transform.localPosition = position;

            // Make frame LARGER than the shaft opening to cover any edge gaps
            // Shaft opening is 3.5x3.5m, we make frame 6.5x5.5m for full coverage
            float frameWidth = 6.5f;
            float frameHeight = 5.5f;
            float frameDepth = 1.5f; // Extend 1.5m into the shaft to fully cover the wall opening
            float frameThickness = 0.8f;

            // Left frame - extends into shaft to cover left edge
            GameObject left = GameObject.CreatePrimitive(PrimitiveType.Cube);
            left.name = "Frame_Left";
            left.transform.SetParent(frameContainer.transform);
            left.transform.localPosition = new Vector3(-frameWidth / 2f + frameThickness / 2f, frameHeight / 2f, -frameDepth / 2f);
            left.transform.localScale = new Vector3(frameThickness, frameHeight, frameDepth);
            left.transform.localRotation = Quaternion.Euler(0, 0, -3);
            left.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(left.GetComponent<BoxCollider>());

            // Right frame - extends into shaft to cover right edge
            GameObject right = GameObject.CreatePrimitive(PrimitiveType.Cube);
            right.name = "Frame_Right";
            right.transform.SetParent(frameContainer.transform);
            right.transform.localPosition = new Vector3(frameWidth / 2f - frameThickness / 2f, frameHeight / 2f, -frameDepth / 2f);
            right.transform.localScale = new Vector3(frameThickness, frameHeight, frameDepth);
            right.transform.localRotation = Quaternion.Euler(0, 0, 3);
            right.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(right.GetComponent<BoxCollider>());

            // Top frame - extends into shaft to cover top edge
            GameObject top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.name = "Frame_Top";
            top.transform.SetParent(frameContainer.transform);
            top.transform.localPosition = new Vector3(0, frameHeight - frameThickness / 2f, -frameDepth / 2f);
            top.transform.localScale = new Vector3(frameWidth, frameThickness, frameDepth);
            top.transform.localRotation = Quaternion.Euler(-3, 0, 0);
            top.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(top.GetComponent<BoxCollider>());

            // Bottom frame - extends into shaft to cover bottom edge
            GameObject bottom = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bottom.name = "Frame_Bottom";
            bottom.transform.SetParent(frameContainer.transform);
            bottom.transform.localPosition = new Vector3(0, frameThickness / 2f, -frameDepth / 2f);
            bottom.transform.localScale = new Vector3(frameWidth, frameThickness, frameDepth);
            bottom.transform.localRotation = Quaternion.Euler(3, 0, 0);
            bottom.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(bottom.GetComponent<BoxCollider>());

            // Corner pieces to fill in diagonal gaps
            CreateCornerPiece(frameContainer.transform, "Corner_TopLeft",
                new Vector3(-frameWidth / 2f + 0.3f, frameHeight - 0.3f, -frameDepth / 2f),
                frameThickness * 0.8f, material);
            CreateCornerPiece(frameContainer.transform, "Corner_TopRight",
                new Vector3(frameWidth / 2f - 0.3f, frameHeight - 0.3f, -frameDepth / 2f),
                frameThickness * 0.8f, material);
            CreateCornerPiece(frameContainer.transform, "Corner_BottomLeft",
                new Vector3(-frameWidth / 2f + 0.3f, 0.3f, -frameDepth / 2f),
                frameThickness * 0.8f, material);
            CreateCornerPiece(frameContainer.transform, "Corner_BottomRight",
                new Vector3(frameWidth / 2f - 0.3f, 0.3f, -frameDepth / 2f),
                frameThickness * 0.8f, material);
        }

        private static void CreateCornerPiece(Transform parent, string name, Vector3 position, float size, Material material)
        {
            GameObject corner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            corner.name = name;
            corner.transform.SetParent(parent);
            corner.transform.localPosition = position;
            corner.transform.localScale = new Vector3(size, size, size);
            corner.transform.localRotation = Quaternion.Euler(15, 15, 15);
            corner.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(corner.GetComponent<BoxCollider>());
        }

        private static void AddRockProtrusion(Transform parent, Vector3 position, float size, Material material)
        {
            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.name = "Rock";
            rock.transform.SetParent(parent);
            rock.transform.localPosition = position;
            rock.transform.localScale = new Vector3(size, size * 0.8f, size * 0.6f);
            rock.transform.localRotation = Quaternion.Euler(
                Random.Range(-20f, 20f),
                Random.Range(-20f, 20f),
                Random.Range(-20f, 20f)
            );
            rock.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(rock.GetComponent<BoxCollider>()); // Remove collider - decorative only
        }

        private static GameObject CreateQuad(string name, Vector3 position, Vector3 scale,
            Quaternion rotation, Material material, Transform parent)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent);
            quad.transform.localPosition = position;
            quad.transform.localRotation = rotation;
            quad.transform.localScale = scale;

            // Remove default collider (we'll add our own)
            MeshCollider mc = quad.GetComponent<MeshCollider>();
            if (mc != null) Object.DestroyImmediate(mc);

            // Apply material
            MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return quad;
        }

        private static void AddBoxCollider(GameObject obj, Vector3 size)
        {
            BoxCollider collider = obj.AddComponent<BoxCollider>();
            collider.size = new Vector3(1, 1, size.z / obj.transform.localScale.x);
        }

        private static GameObject CreatePillar(string name, Vector3 position, Vector3 scale,
            Material material, Transform parent)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = name;
            pillar.transform.SetParent(parent);
            pillar.transform.localPosition = position;
            pillar.transform.localScale = scale;

            // Apply material
            MeshRenderer renderer = pillar.GetComponent<MeshRenderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return pillar;
        }

        private static void SavePrefab(GameObject obj, string path)
        {
            // Check if prefab already exists
            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existingPrefab != null)
            {
                // Replace existing prefab
                PrefabUtility.SaveAsPrefabAsset(obj, path);
            }
            else
            {
                // Create new prefab
                PrefabUtility.SaveAsPrefabAsset(obj, path);
            }
        }

        [MenuItem("Tools/Under The Floor/Generate Room Prefabs", true)]
        private static bool ValidateGenerateRoomPrefabs()
        {
            // Only enable in edit mode
            return !Application.isPlaying;
        }
    }
}
#endif
