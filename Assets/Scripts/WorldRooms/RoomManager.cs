using System;
using System.Collections.Generic;
using UnityEngine;
using UnderTheFloor.DiggingV2;

namespace UnderTheFloor.WorldRooms
{
    /// <summary>
    /// Core manager for spawning and tracking underground rooms.
    /// Integrates with ModularShaftWallManager to create openings for rooms.
    /// Attach to a WorldRoomsManager GameObject in BasementScene.
    /// </summary>
    public class RoomManager : MonoBehaviour
    {
        [Header("Database Reference")]
        [Tooltip("Reference to the RoomsDatabase asset containing all layer configs")]
        [SerializeField] private RoomsDatabase roomsDatabase;

        [Header("Scene References")]
        [Tooltip("Transform at the center of the main dig shaft (drag from scene)")]
        [SerializeField] private Transform digShaftCenter;

        [Tooltip("Reference to the modular shaft wall manager")]
        [SerializeField] private ModularShaftWallManager shaftWallManager;

        [Tooltip("Optional reference to player Transform for discovery detection")]
        [SerializeField] private Transform playerTransform;

        [Header("Spawn Settings")]
        [Tooltip("Minimum vertical spacing between rooms in the same layer (meters)")]
        [Range(5f, 20f)]
        [SerializeField] private float minVerticalSpacingBetweenRooms = 10f;

        [Tooltip("Maximum number of rooms to spawn per layer (for V1, use 1-2)")]
        [Range(1, 5)]
        [SerializeField] private int maxRoomsPerLayer = 1;

        [Tooltip("Distance from shaft wall to place rooms")]
        [Range(0.5f, 5f)]
        [SerializeField] private float roomOffsetFromWall = 1f;

        [Header("Discovery Settings")]
        [Tooltip("Distance from room center at which player 'discovers' the room")]
        [Range(1f, 10f)]
        [SerializeField] private float discoveryRadius = 4f;

        [Header("Debug")]
        [Tooltip("Show room positions and bounds in Scene View")]
        [SerializeField] private bool showDebugGizmos = true;

        [Tooltip("Color for Layer 1 rooms in gizmos")]
        [SerializeField] private Color layer1GizmoColor = new Color(0.6f, 0.4f, 0.2f, 0.5f);

        [Tooltip("Color for Layer 2 rooms in gizmos")]
        [SerializeField] private Color layer2GizmoColor = new Color(0.4f, 0.35f, 0.3f, 0.5f);

        // Internal tracking
        private List<SpawnedRoomInfo> _spawnedRooms = new List<SpawnedRoomInfo>();
        private Transform _spawnedRoomsRoot;
        private DepthManager _depthManager;
        private bool _isInitialized = false;

        // Track which sides have been used at each depth to distribute rooms
        private Dictionary<int, List<ShaftSide>> _usedSidesPerLayer = new Dictionary<int, List<ShaftSide>>();

        // Public access to spawned rooms
        public IReadOnlyList<SpawnedRoomInfo> SpawnedRooms => _spawnedRooms.AsReadOnly();

        private void Awake()
        {
            ValidateReferences();
        }

        private void Start()
        {
            if (!_isInitialized)
            {
                Initialize();
            }
        }

        private void ValidateReferences()
        {
            if (roomsDatabase == null)
            {
                Debug.LogWarning("[RoomManager] roomsDatabase is not assigned. Room spawning disabled.");
                enabled = false;
                return;
            }

            if (digShaftCenter == null)
            {
                Debug.LogError("[RoomManager] digShaftCenter Transform is not assigned! Please assign the dig area center Transform.");
                enabled = false;
                return;
            }
        }

        private void Initialize()
        {
            // Find DepthManager
            _depthManager = FindObjectOfType<DepthManager>();
            if (_depthManager == null)
            {
                Debug.LogWarning("[RoomManager] DepthManager not found in scene. Room spawning will proceed but depth events won't be tracked.");
            }
            else
            {
                // Subscribe to depth events (for future use)
                _depthManager.OnDepthBelowSoilChanged += OnDepthChanged;
            }

            // Find ModularShaftWallManager if not assigned
            if (shaftWallManager == null)
            {
                shaftWallManager = FindObjectOfType<ModularShaftWallManager>();
                if (shaftWallManager != null)
                {
                    Debug.Log("[RoomManager] Auto-found ModularShaftWallManager.");
                }
            }

            // Find player if not assigned
            if (playerTransform == null)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    playerTransform = player.transform;
                    Debug.Log("[RoomManager] Auto-found Player Transform via tag.");
                }
                else
                {
                    player = GameObject.Find("Player");
                    if (player != null)
                    {
                        playerTransform = player.transform;
                        Debug.Log("[RoomManager] Auto-found Player Transform via name.");
                    }
                }
            }

            // Create container for spawned rooms
            CreateSpawnedRoomsRoot();

            // Wait a frame for shaft walls to be built, then spawn rooms
            StartCoroutine(SpawnRoomsAfterDelay());

            _isInitialized = true;
            Debug.Log($"[RoomManager] Initialized. Database has {roomsDatabase.ConfiguredLayerCount} layer configs.");
        }

        private System.Collections.IEnumerator SpawnRoomsAfterDelay()
        {
            // Wait for shaft walls to be built
            float timeout = 5f; // Maximum wait time in seconds
            float elapsed = 0f;

            while (shaftWallManager != null && !shaftWallManager.IsBuilt && elapsed < timeout)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }

            if (shaftWallManager == null)
            {
                Debug.LogWarning("[RoomManager] shaftWallManager is null - cannot wait for walls to build");
            }
            else if (!shaftWallManager.IsBuilt)
            {
                Debug.LogWarning($"[RoomManager] Timed out waiting for shaft walls to build after {timeout}s");
            }
            else
            {
                Debug.Log($"[RoomManager] Shaft walls built, waited {elapsed:F2}s. Spawning rooms...");
            }

            SpawnInitialRooms();
        }

        private void CreateSpawnedRoomsRoot()
        {
            var rootGO = new GameObject("SpawnedRoomsRoot");
            rootGO.transform.SetParent(transform);
            rootGO.transform.localPosition = Vector3.zero;
            _spawnedRoomsRoot = rootGO.transform;
        }

        private void SpawnInitialRooms()
        {
            Debug.Log("[RoomManager] Spawning initial rooms for configured layers...");

            foreach (int layerIndex in roomsDatabase.GetAllLayerIndices())
            {
                _usedSidesPerLayer[layerIndex] = new List<ShaftSide>();

                var layerConfig = roomsDatabase.GetConfigForLayer(layerIndex);
                if (layerConfig != null)
                {
                    SpawnRoomsForLayer(layerConfig);
                }
            }

            Debug.Log($"[RoomManager] Total rooms spawned: {_spawnedRooms.Count}");
        }

        private void SpawnRoomsForLayer(LayerRoomConfig layerConfig)
        {
            int roomsToSpawn = Mathf.Min(maxRoomsPerLayer, layerConfig.CalculateExpectedRoomCount());
            roomsToSpawn = Mathf.Max(1, roomsToSpawn);

            Debug.Log($"[RoomManager] Spawning {roomsToSpawn} room(s) for Layer {layerConfig.layerIndex}...");

            for (int i = 0; i < roomsToSpawn; i++)
            {
                SpawnSingleRoom(layerConfig, i);
            }
        }

        private void SpawnSingleRoom(LayerRoomConfig layerConfig, int roomIndex)
        {
            // Select a random room definition from this layer's config
            RoomDefinition roomDef = layerConfig.SelectRandomRoom();
            if (roomDef == null)
            {
                Debug.LogWarning($"[RoomManager] No valid room definition found for Layer {layerConfig.layerIndex}");
                return;
            }

            if (roomDef.roomPrefab == null)
            {
                Debug.LogWarning($"[RoomManager] Room definition '{roomDef.roomId}' has no prefab assigned!");
                return;
            }

            // Calculate spawn depth (center of layer, with slight offset if multiple rooms)
            float depthOffset = roomIndex * minVerticalSpacingBetweenRooms;
            float targetDepth = layerConfig.CenterDepth + depthOffset;

            // Clamp to layer bounds
            targetDepth = Mathf.Clamp(targetDepth, layerConfig.minDepth + 1f, layerConfig.maxDepth - 1f);

            // Choose a shaft side for this room
            ShaftSide side = ChooseShaftSide(layerConfig.layerIndex);

            // Create opening in shaft wall if manager exists
            ShaftWallSegment segment = null;
            if (shaftWallManager != null)
            {
                if (shaftWallManager.IsBuilt)
                {
                    segment = shaftWallManager.CreateOpeningAtDepth(targetDepth, side);
                    if (segment != null)
                    {
                        Debug.Log($"[RoomManager] Created opening at depth {targetDepth:F1}m on {side} side, segment.worldPosition={segment.worldPosition}");
                    }
                    else
                    {
                        Debug.LogWarning($"[RoomManager] Failed to create opening at depth {targetDepth:F1}m on {side} side (CreateOpeningAtDepth returned null)");
                    }
                }
                else
                {
                    Debug.LogWarning($"[RoomManager] Cannot create opening - shaftWallManager.IsBuilt is FALSE!");
                }
            }
            else
            {
                Debug.LogWarning($"[RoomManager] Cannot create opening - shaftWallManager is NULL!");
            }

            // Calculate spawn position aligned to the shaft wall opening
            Vector3 spawnPosition = CalculateSpawnPositionAlignedToWall(roomDef, targetDepth, side, segment);

            // Calculate room rotation to face the shaft
            Quaternion roomRotation = CalculateRoomRotation(side);

            // Instantiate the room
            GameObject roomInstance = Instantiate(roomDef.roomPrefab, spawnPosition, roomRotation, _spawnedRoomsRoot);
            roomInstance.name = $"Room_{roomDef.roomId}_{layerConfig.layerIndex}_{roomIndex}";

            // Track the spawned room
            var roomInfo = new SpawnedRoomInfo
            {
                definition = roomDef,
                layerIndex = layerConfig.layerIndex,
                depth = targetDepth,
                worldPosition = spawnPosition,
                instance = roomInstance,
                isDiscovered = false,
                shaftSide = side,
                wallSegment = segment
            };
            _spawnedRooms.Add(roomInfo);

            // Mark this side as used for this layer
            if (!_usedSidesPerLayer.ContainsKey(layerConfig.layerIndex))
            {
                _usedSidesPerLayer[layerConfig.layerIndex] = new List<ShaftSide>();
            }
            _usedSidesPerLayer[layerConfig.layerIndex].Add(side);

            // Calculate distance for logging
            Vector3 horizontalOffset = spawnPosition - digShaftCenter.position;
            horizontalOffset.y = 0;
            float distance = horizontalOffset.magnitude;

            Debug.Log($"[RoomManager] Spawned room '{roomDef.displayName}' (ID: {roomDef.roomId}) at depth {targetDepth:F1}m, " +
                      $"distance {distance:F1}m on {side} side (Layer {layerConfig.layerIndex})");
        }

        private ShaftSide ChooseShaftSide(int layerIndex)
        {
            // Get available sides
            ShaftSide[] allSides = { ShaftSide.North, ShaftSide.South, ShaftSide.East, ShaftSide.West };
            List<ShaftSide> availableSides = new List<ShaftSide>();

            // Check which sides are enabled and not yet used in this layer
            foreach (var side in allSides)
            {
                bool enabled = true;
                if (shaftWallManager != null && shaftWallManager.Config != null)
                {
                    enabled = shaftWallManager.Config.IsSideEnabled(side);
                }

                if (enabled)
                {
                    if (!_usedSidesPerLayer.ContainsKey(layerIndex) ||
                        !_usedSidesPerLayer[layerIndex].Contains(side))
                    {
                        availableSides.Add(side);
                    }
                }
            }

            // If all sides used, allow reuse
            if (availableSides.Count == 0)
            {
                foreach (var side in allSides)
                {
                    bool enabled = true;
                    if (shaftWallManager != null && shaftWallManager.Config != null)
                    {
                        enabled = shaftWallManager.Config.IsSideEnabled(side);
                    }
                    if (enabled)
                    {
                        availableSides.Add(side);
                    }
                }
            }

            // Pick random from available
            if (availableSides.Count > 0)
            {
                return availableSides[UnityEngine.Random.Range(0, availableSides.Count)];
            }

            return ShaftSide.North; // Fallback
        }

        private Vector3 CalculateSpawnPositionAlignedToWall(RoomDefinition roomDef, float targetDepth, ShaftSide side, ShaftWallSegment segment)
        {
            Vector3 basePosition = digShaftCenter.position;

            // Get shaft dimensions (defaults match 12x12 terrain)
            float wallThickness = 0.4f;

            if (shaftWallManager != null && shaftWallManager.Config != null)
            {
                if (shaftWallManager.Config.defaultSegmentConfig != null)
                {
                    wallThickness = shaftWallManager.Config.defaultSegmentConfig.thickness;
                }
            }

            // Get direction from shaft center (outward from shaft)
            Vector3 direction = ModularShaftConfig.GetSideDirection(side);

            // Room half depth for offset calculation
            float roomHalfDepth = roomDef.sizeApproximation.z / 2f;

            // Calculate world Y position (default)
            float shaftTopY = basePosition.y;
            if (_depthManager != null)
            {
                shaftTopY = _depthManager.BasementFloorY;
            }
            float worldY = shaftTopY - targetDepth;

            Vector3 result;

            // If we have a segment, align room directly to the segment's position
            if (segment != null)
            {
                // Use the segment's actual world position for alignment
                Vector3 segmentPos = segment.worldPosition;

                // Calculate Y: align room floor with opening bottom
                // segment.worldPosition.y is at segment CENTER
                // Opening is centered in segment, opening height = 4m
                float openingHeight = 4f;
                float openingBottomY = segmentPos.y - openingHeight / 2f;
                worldY = openingBottomY;

                // Calculate perpendicular offset from wall to room center
                // Room entrance should be at the wall outer face
                // Room center = wall position + (wallThickness/2) + roomHalfDepth + roomOffsetFromWall
                float perpendicularOffset = (wallThickness / 2f) + roomHalfDepth + roomOffsetFromWall;

                // Position room using segment's actual position
                // For North/South walls: X matches segment, Z is offset
                // For East/West walls: Z matches segment, X is offset
                if (side == ShaftSide.North || side == ShaftSide.South)
                {
                    result = new Vector3(
                        segmentPos.x,  // Align X with segment (horizontal alignment along wall)
                        worldY,
                        segmentPos.z + direction.z * perpendicularOffset  // Offset Z perpendicular to wall
                    );
                }
                else // East or West
                {
                    result = new Vector3(
                        segmentPos.x + direction.x * perpendicularOffset,  // Offset X perpendicular to wall
                        worldY,
                        segmentPos.z   // Align Z with segment (horizontal alignment along wall)
                    );
                }

                Debug.Log($"[RoomManager] Position aligned to segment: segmentPos={segmentPos}, " +
                          $"side={side}, perpOffset={perpendicularOffset:F2}, openingBottomY={openingBottomY:F2} => result={result}");
            }
            else
            {
                // Fallback: use shaft center + direction offset (old behavior)
                float shaftHalfWidth = 6f;
                float shaftHalfLength = 6f;
                if (shaftWallManager != null && shaftWallManager.Config != null)
                {
                    shaftHalfWidth = shaftWallManager.Config.shaftHalfWidth;
                    shaftHalfLength = shaftWallManager.Config.shaftHalfLength;
                }

                float distanceFromCenter = (side == ShaftSide.North || side == ShaftSide.South)
                    ? shaftHalfLength
                    : shaftHalfWidth;

                float totalOffset = distanceFromCenter + roomHalfDepth + roomOffsetFromWall;

                result = new Vector3(
                    basePosition.x + direction.x * totalOffset,
                    worldY,
                    basePosition.z + direction.z * totalOffset
                );

                Debug.Log($"[RoomManager] Position fallback (no segment): base={basePosition}, " +
                          $"totalOffset={totalOffset:F2} => result={result}");
            }

            return result;
        }

        private Quaternion CalculateRoomRotation(ShaftSide side)
        {
            // Room prefab has entrance on South wall (-Z direction at identity rotation)
            // We need to rotate so the entrance faces TOWARD the shaft center
            //
            // If room is on North side of shaft -> entrance should face South (-Z) -> no rotation needed
            // If room is on South side of shaft -> entrance should face North (+Z) -> rotate 180°
            // If room is on East side of shaft -> entrance should face West (-X) -> rotate 90° (CCW)
            // If room is on West side of shaft -> entrance should face East (+X) -> rotate -90° (CW)
            return side switch
            {
                ShaftSide.North => Quaternion.Euler(0, 0, 0),     // Entrance faces south (toward shaft)
                ShaftSide.South => Quaternion.Euler(0, 180, 0),   // Entrance faces north (toward shaft)
                ShaftSide.East => Quaternion.Euler(0, 90, 0),     // Entrance faces west (toward shaft)
                ShaftSide.West => Quaternion.Euler(0, -90, 0),    // Entrance faces east (toward shaft)
                _ => Quaternion.identity
            };
        }

        private void Update()
        {
            CheckPlayerDiscovery();
        }

        private void CheckPlayerDiscovery()
        {
            if (playerTransform == null)
                return;

            Vector3 playerPos = playerTransform.position;

            foreach (var roomInfo in _spawnedRooms)
            {
                if (roomInfo.isDiscovered)
                    continue;

                float distance = Vector3.Distance(playerPos, roomInfo.worldPosition);
                if (distance <= discoveryRadius)
                {
                    roomInfo.isDiscovered = true;
                    OnRoomDiscovered(roomInfo);
                }
            }
        }

        private void OnRoomDiscovered(SpawnedRoomInfo roomInfo)
        {
            Debug.Log($"[RoomManager] Player discovered room: {roomInfo.definition.displayName} (Layer {roomInfo.layerIndex}, depth {roomInfo.depth:F1}m, {roomInfo.shaftSide} side)");

            // Future: Trigger events, show UI notification, etc.
            // RoomDiscovered?.Invoke(roomInfo);
        }

        private void OnDepthChanged(float newDepth)
        {
            // For future use: could spawn rooms dynamically as player reaches new depths
            // For V1, rooms are pre-spawned at Start
        }

        private void OnDestroy()
        {
            if (_depthManager != null)
            {
                _depthManager.OnDepthBelowSoilChanged -= OnDepthChanged;
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!showDebugGizmos)
                return;

            // Draw dig shaft center
            if (digShaftCenter != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(digShaftCenter.position, 1f);
                UnityEditor.Handles.Label(digShaftCenter.position + Vector3.up * 2f, "Dig Shaft Center");
            }

            // Draw spawned rooms
            foreach (var roomInfo in _spawnedRooms)
            {
                DrawRoomGizmo(roomInfo);
            }
        }

        private void DrawRoomGizmo(SpawnedRoomInfo roomInfo)
        {
            if (roomInfo == null || roomInfo.definition == null)
                return;

            // Select color based on layer
            Color gizmoColor = roomInfo.layerIndex switch
            {
                1 => layer1GizmoColor,
                2 => layer2GizmoColor,
                _ => new Color(0.5f, 0.5f, 0.5f, 0.5f)
            };

            // Discovered rooms are brighter
            if (roomInfo.isDiscovered)
            {
                gizmoColor = new Color(gizmoColor.r * 1.5f, gizmoColor.g * 1.5f, gizmoColor.b * 1.5f, gizmoColor.a);
            }

            Gizmos.color = gizmoColor;

            // Draw wire cube for room bounds
            Vector3 size = roomInfo.definition.sizeApproximation;
            Gizmos.matrix = Matrix4x4.TRS(roomInfo.worldPosition, roomInfo.instance != null ? roomInfo.instance.transform.rotation : Quaternion.identity, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, size);

            // Draw filled cube with transparency
            Color fillColor = gizmoColor;
            fillColor.a = 0.2f;
            Gizmos.color = fillColor;
            Gizmos.DrawCube(Vector3.zero, size);

            Gizmos.matrix = Matrix4x4.identity;

            // Draw discovery radius
            Gizmos.color = new Color(0f, 1f, 0f, 0.3f);
            Gizmos.DrawWireSphere(roomInfo.worldPosition, discoveryRadius);

            // Draw label
            string label = $"{roomInfo.definition.displayName}\nL{roomInfo.layerIndex} @ {roomInfo.depth:F1}m\n{roomInfo.shaftSide}";
            if (roomInfo.isDiscovered)
                label += "\n(DISCOVERED)";
            UnityEditor.Handles.Label(roomInfo.worldPosition + Vector3.up * 3f, label);

            // Draw line to shaft center
            if (digShaftCenter != null)
            {
                Gizmos.color = new Color(1f, 1f, 0f, 0.3f);
                Gizmos.DrawLine(roomInfo.worldPosition, new Vector3(digShaftCenter.position.x, roomInfo.worldPosition.y, digShaftCenter.position.z));
            }
        }
#endif
    }

    /// <summary>
    /// Information about a spawned room instance.
    /// </summary>
    [Serializable]
    public class SpawnedRoomInfo
    {
        public RoomDefinition definition;
        public int layerIndex;
        public float depth;
        public Vector3 worldPosition;
        public GameObject instance;
        public bool isDiscovered;
        public ShaftSide shaftSide;
        public ShaftWallSegment wallSegment;
    }
}
