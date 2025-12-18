using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Moves the world root upward as the player digs deeper.
    /// This keeps the player at a stable Y position while the world descends.
    /// Uses RAW depth (physical distance from basement) for movement, not adjusted depth.
    /// </summary>
    public class DepthVerticalMover : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("The root transform to move (WorldRoot). If null, will try to find or create one.")]
        [SerializeField] private Transform worldRoot;

        [Header("Movement Settings")]
        [Tooltip("World units moved per meter of depth. E.g., 1.0 means 1 Unity unit per meter depth.")]
        [SerializeField] private float worldUnitsPerMeter = 1.0f;

        [Tooltip("Smooth damp time for vertical movement. Lower = faster response.")]
        [SerializeField] private float smoothTime = 0.3f;

        [Tooltip("Maximum movement speed in units per second.")]
        [SerializeField] private float maxSpeed = 20f;

        [Tooltip("How often to check depth and update target (seconds).")]
        [SerializeField] private float updateInterval = 0.1f;

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        // SmoothDamp state
        private float currentYVelocity;
        private float targetWorldRootY;
        private float initialWorldRootY;
        private float _updateTimer;

        private void Start()
        {
            // Find or validate world root
            if (worldRoot == null)
            {
                worldRoot = FindOrCreateWorldRoot();
            }

            if (worldRoot != null)
            {
                initialWorldRootY = worldRoot.position.y;
                targetWorldRootY = initialWorldRootY;

                if (enableDebugLogs)
                    Debug.Log($"[VERTICAL] Initialized. WorldRoot: {worldRoot.name}, initial Y: {initialWorldRootY}");
            }
            else
            {
                Debug.LogError("[VERTICAL] No WorldRoot found or created! Vertical movement disabled.");
                enabled = false;
                return;
            }

            // We no longer subscribe to OnDepthChanged because it fires with adjusted depth
            // Instead, we read RAW depth directly in Update() for proper world movement
            if (DepthManager.Instance == null && FindObjectOfType<DepthManager>() == null)
            {
                Debug.LogWarning("[VERTICAL] DepthManager not found - vertical movement won't respond to depth!");
            }
            else if (enableDebugLogs)
            {
                Debug.Log("[VERTICAL] Will read raw depth from DepthManager in Update()");
            }
        }

        private void OnDestroy()
        {
            // No event unsubscription needed anymore
        }

        private Transform FindOrCreateWorldRoot()
        {
            // First try to find existing WorldRoot
            GameObject worldRootObj = GameObject.Find("WorldRoot");
            if (worldRootObj != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[VERTICAL] Found existing WorldRoot");
                return worldRootObj.transform;
            }

            // Try to find Basement as potential root
            GameObject basement = GameObject.Find("Basement");
            if (basement != null)
            {
                // Create WorldRoot as parent of Basement
                worldRootObj = new GameObject("WorldRoot");
                worldRootObj.transform.position = Vector3.zero;

                // Reparent Basement under WorldRoot
                basement.transform.SetParent(worldRootObj.transform);

                // Also reparent UndergroundTerrain if it exists
                GameObject underground = GameObject.Find("UndergroundTerrain");
                if (underground != null)
                {
                    underground.transform.SetParent(worldRootObj.transform);
                }

                if (enableDebugLogs)
                    Debug.Log("[VERTICAL] Created WorldRoot and reparented Basement/UndergroundTerrain");

                return worldRootObj.transform;
            }

            Debug.LogWarning("[VERTICAL] Could not find Basement to create WorldRoot hierarchy");
            return null;
        }

        /// <summary>
        /// Update target Y based on raw depth from DepthManager.
        /// </summary>
        private void UpdateTargetFromRawDepth()
        {
            if (DepthManager.Instance == null) return;

            // Use RAW depth (physical distance from basement) for world movement
            float rawDepthMeters = DepthManager.Instance.CurrentRawDepthMeters;

            // Calculate target Y offset (world moves UP as player digs DOWN)
            float yOffset = rawDepthMeters * worldUnitsPerMeter;
            float newTargetY = initialWorldRootY + yOffset;

            // Only log if target changed significantly
            if (enableDebugLogs && Mathf.Abs(newTargetY - targetWorldRootY) > 0.01f)
            {
                Debug.Log($"[VERTICAL] Raw depth: {rawDepthMeters:F1}m, target world root Y -> {newTargetY:F2}");
            }

            targetWorldRootY = newTargetY;
        }

        private void Update()
        {
            if (worldRoot == null) return;

            // Periodically update target from raw depth
            _updateTimer -= Time.deltaTime;
            if (_updateTimer <= 0f)
            {
                _updateTimer = updateInterval;
                UpdateTargetFromRawDepth();
            }

            // Smoothly move toward target
            Vector3 currentPos = worldRoot.position;
            float newY = Mathf.SmoothDamp(currentPos.y, targetWorldRootY, ref currentYVelocity, smoothTime, maxSpeed);

            if (!Mathf.Approximately(currentPos.y, newY))
            {
                worldRoot.position = new Vector3(currentPos.x, newY, currentPos.z);
            }
        }

        /// <summary>
        /// Manually set the world root transform.
        /// </summary>
        public void SetWorldRoot(Transform root)
        {
            worldRoot = root;
            if (worldRoot != null)
            {
                initialWorldRootY = worldRoot.position.y;
                targetWorldRootY = initialWorldRootY;
            }
        }

        /// <summary>
        /// Reset the world root to its initial position.
        /// </summary>
        public void ResetPosition()
        {
            if (worldRoot != null)
            {
                targetWorldRootY = initialWorldRootY;
                worldRoot.position = new Vector3(worldRoot.position.x, initialWorldRootY, worldRoot.position.z);
                currentYVelocity = 0f;

                if (enableDebugLogs)
                    Debug.Log($"[VERTICAL] Reset world root to Y = {initialWorldRootY}");
            }
        }
    }
}
