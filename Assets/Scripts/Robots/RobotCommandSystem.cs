using System.Collections.Generic;
using UnityEngine;

namespace UnderTheFloor.Robots
{
    /// <summary>
    /// System for player to command robots.
    /// Handles pointing at locations and sending commands to active robots.
    /// </summary>
    public class RobotCommandSystem : MonoBehaviour
    {
        #region Singleton

        public static RobotCommandSystem Instance { get; private set; }

        #endregion

        #region Serialized Fields

        [Header("Command Settings")]
        [Tooltip("Key to issue dig command (point and click)")]
        [SerializeField] private KeyCode commandKey = KeyCode.Mouse1; // Right click

        [Tooltip("Key to recall robot to player")]
        [SerializeField] private KeyCode recallKey = KeyCode.R;

        [Tooltip("Key to stop robot")]
        [SerializeField] private KeyCode stopKey = KeyCode.X;

        [Tooltip("Key to cycle through robots")]
        [SerializeField] private KeyCode cycleRobotKey = KeyCode.Tab;

        [Header("Targeting")]
        [Tooltip("Maximum range for targeting")]
        [SerializeField] private float maxTargetRange = 50f;

        [Tooltip("Layer mask for valid target surfaces")]
        [SerializeField] private LayerMask targetLayers = -1;

        [Header("Visual Feedback")]
        [Tooltip("Prefab for target marker")]
        [SerializeField] private GameObject targetMarkerPrefab;

        [Tooltip("Color for valid target")]
        [SerializeField] private Color validTargetColor = new Color(0.2f, 1f, 0.4f, 0.6f);

        [Tooltip("Color for invalid target")]
        [SerializeField] private Color invalidTargetColor = new Color(1f, 0.3f, 0.2f, 0.6f);

        [Tooltip("Show target marker while aiming")]
        [SerializeField] private bool showTargetMarker = true;

        [Tooltip("Key to toggle target marker visibility")]
        [SerializeField] private KeyCode toggleMarkerKey = KeyCode.T;

        [Header("UI")]
        [Tooltip("Reference to robot status UI")]
        [SerializeField] private RobotStatusUI statusUI;

        #endregion

        #region Private Fields

        private List<MiningRobotBase> registeredRobots = new List<MiningRobotBase>();
        private MiningRobotBase selectedRobot;
        private int selectedRobotIndex = -1;

        private GameObject targetMarker;
        private Renderer targetMarkerRenderer;
        private bool isTargeting = false;
        private Vector3 currentTargetPosition;
        private Vector3 currentTargetNormal; // Surface normal for directional digging
        private bool isValidTarget = false;

        // Persistent dig area marker
        private GameObject digAreaMarker;
        private Vector3 activeDigPosition;
        private Vector3 activeDigNormal;
        private float activeDigRadius;
        private bool hasActiveDigArea = false;

        private Camera mainCamera;

        #endregion

        #region Properties

        public MiningRobotBase SelectedRobot => selectedRobot;
        public IReadOnlyList<MiningRobotBase> RegisteredRobots => registeredRobots.AsReadOnly();
        public bool IsTargeting => isTargeting;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            mainCamera = Camera.main;
            CreateTargetMarker();
            CreateDigAreaMarker();

            // Find status UI if not assigned
            if (statusUI == null)
            {
                statusUI = FindObjectOfType<RobotStatusUI>();
            }
        }

        private void Update()
        {
            HandleInput();
            UpdateTargeting();
            UpdateDigAreaMarker();
        }

        #endregion

        #region Input Handling

        private void HandleInput()
        {
            // Toggle target marker visibility
            if (Input.GetKeyDown(toggleMarkerKey))
            {
                showTargetMarker = !showTargetMarker;
                if (!showTargetMarker)
                {
                    HideTargetMarker();
                }
                Debug.Log($"[RobotCommandSystem] Target marker {(showTargetMarker ? "ON" : "OFF")}");
            }

            // Cycle through robots
            if (Input.GetKeyDown(cycleRobotKey))
            {
                CycleSelectedRobot();
            }

            // Command key (right click by default)
            if (Input.GetKeyDown(commandKey))
            {
                if (isValidTarget && selectedRobot != null)
                {
                    SendDigCommand(currentTargetPosition, currentTargetNormal);
                }
            }

            // Recall robot
            if (Input.GetKeyDown(recallKey))
            {
                RecallSelectedRobot();
            }

            // Stop robot
            if (Input.GetKeyDown(stopKey))
            {
                StopSelectedRobot();
            }
        }

        #endregion

        #region Targeting

        private void UpdateTargeting()
        {
            if (selectedRobot == null || !selectedRobot.IsActive)
            {
                HideTargetMarker();
                return;
            }

            // Raycast from camera
            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit, maxTargetRange, targetLayers))
            {
                currentTargetPosition = hit.point;
                currentTargetNormal = hit.normal; // Store surface normal for dig direction
                isValidTarget = IsValidTargetPosition(hit);

                // Only show marker if enabled
                if (showTargetMarker)
                {
                    ShowTargetMarker(currentTargetPosition, isValidTarget, currentTargetNormal);
                }
                else
                {
                    HideTargetMarker();
                }
            }
            else
            {
                isValidTarget = false;
                currentTargetNormal = Vector3.up; // Default to up
                HideTargetMarker();
            }
        }

        private bool IsValidTargetPosition(RaycastHit hit)
        {
            // Check if it's diggable terrain
            var terrainManager = DiggingV2.UndergroundTerrainManager.Instance;
            if (terrainManager != null)
            {
                // Must be below basement floor level
                if (hit.point.y > terrainManager.basementFloorY)
                {
                    return false;
                }

                // Check if inside terrain bounds
                if (terrainManager.IsInsideBounds(hit.point))
                {
                    return true;
                }
            }

            // Also valid if hitting terrain layer
            int terrainLayer = LayerMask.NameToLayer("Diggable");
            if (terrainLayer >= 0 && hit.collider.gameObject.layer == terrainLayer)
            {
                return true;
            }

            // For testing, allow any underground surface
            return hit.point.y < 0;
        }

        private void CreateTargetMarker()
        {
            if (targetMarkerPrefab != null)
            {
                targetMarker = Instantiate(targetMarkerPrefab);
                targetMarkerRenderer = targetMarker.GetComponent<Renderer>();
            }
            else
            {
                // Create a ring marker using LineRenderer
                targetMarker = new GameObject("RobotTargetMarker");

                // Add LineRenderer for the ring - use WORLD SPACE so we can conform to terrain
                LineRenderer line = targetMarker.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.loop = true;
                line.positionCount = 32;
                line.startWidth = 0.12f;
                line.endWidth = 0.12f;

                // Initial positions (will be updated in ShowTargetMarker)
                for (int i = 0; i < 32; i++)
                {
                    line.SetPosition(i, Vector3.zero);
                }

                // Create material
                Material mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                if (mat.shader.name == "Hidden/InternalErrorShader")
                {
                    mat = new Material(Shader.Find("Unlit/Color"));
                }
                mat.color = validTargetColor;
                line.material = mat;
                line.startColor = validTargetColor;
                line.endColor = validTargetColor;

                // Add a center dot
                GameObject centerDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                centerDot.name = "CenterDot";
                centerDot.transform.SetParent(targetMarker.transform);
                centerDot.transform.localPosition = Vector3.zero;
                centerDot.transform.localScale = Vector3.one * 0.2f;
                Destroy(centerDot.GetComponent<Collider>());

                var dotRenderer = centerDot.GetComponent<Renderer>();
                dotRenderer.material = mat;
            }

            targetMarker.SetActive(false);
        }

        private void ShowTargetMarker(Vector3 position, bool valid, Vector3 surfaceNormal)
        {
            if (targetMarker == null) return;

            targetMarker.SetActive(true);

            // Position center dot at hit point
            targetMarker.transform.position = position + surfaceNormal * 0.05f;

            // Get current radius
            float radius = 2f;
            if (selectedRobot is DiggerRobot digger)
            {
                radius = digger.DigRadius;
            }

            // Get axes for the circle plane (perpendicular to surface normal)
            Vector3 right = Vector3.Cross(surfaceNormal, Vector3.up).normalized;
            if (right.sqrMagnitude < 0.01f)
            {
                right = Vector3.Cross(surfaceNormal, Vector3.forward).normalized;
            }
            Vector3 forward = Vector3.Cross(right, surfaceNormal).normalized;

            // Update colors
            Color targetColor = valid ? validTargetColor : invalidTargetColor;

            LineRenderer line = targetMarker.GetComponent<LineRenderer>();
            if (line != null)
            {
                // Sample terrain at each point around the circle
                int pointCount = line.positionCount;
                for (int i = 0; i < pointCount; i++)
                {
                    float angle = i * Mathf.PI * 2f / pointCount;
                    float x = Mathf.Cos(angle) * radius;
                    float z = Mathf.Sin(angle) * radius;

                    // Calculate world position on the plane
                    Vector3 planePoint = position + right * x + forward * z;

                    // Raycast to find actual terrain surface
                    Vector3 rayOrigin = planePoint + surfaceNormal * 2f; // Start above surface
                    Vector3 rayDir = -surfaceNormal; // Cast toward surface

                    RaycastHit hit;
                    if (Physics.Raycast(rayOrigin, rayDir, out hit, 5f, targetLayers))
                    {
                        // Place point on terrain surface with small offset
                        line.SetPosition(i, hit.point + hit.normal * 0.05f);
                    }
                    else
                    {
                        // No hit - use the plane point
                        line.SetPosition(i, planePoint + surfaceNormal * 0.05f);
                    }
                }

                line.startColor = targetColor;
                line.endColor = targetColor;
                line.material.color = targetColor;
            }

            // Update center dot
            Transform centerDot = targetMarker.transform.Find("CenterDot");
            if (centerDot != null)
            {
                centerDot.transform.position = position + surfaceNormal * 0.05f;
                centerDot.transform.localScale = Vector3.one * 0.2f;

                var dotRenderer = centerDot.GetComponent<Renderer>();
                if (dotRenderer != null)
                {
                    dotRenderer.material.color = targetColor;
                }
            }
        }

        private void HideTargetMarker()
        {
            if (targetMarker != null)
            {
                targetMarker.SetActive(false);
            }
        }

        #endregion

        #region Dig Area Marker

        private void CreateDigAreaMarker()
        {
            // Create a persistent marker showing where the robot is digging
            digAreaMarker = new GameObject("DigAreaMarker");

            // Add LineRenderer for the ring
            LineRenderer line = digAreaMarker.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = 32;
            line.startWidth = 0.15f;
            line.endWidth = 0.15f;

            // Initial positions
            for (int i = 0; i < 32; i++)
            {
                line.SetPosition(i, Vector3.zero);
            }

            // Create orange/yellow material for active dig area
            Material mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (mat.shader.name == "Hidden/InternalErrorShader")
            {
                mat = new Material(Shader.Find("Unlit/Color"));
            }
            Color digAreaColor = new Color(1f, 0.6f, 0.1f, 0.8f); // Orange
            mat.color = digAreaColor;
            line.material = mat;
            line.startColor = digAreaColor;
            line.endColor = digAreaColor;

            // Add center marker
            GameObject centerMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            centerMarker.name = "DigCenter";
            centerMarker.transform.SetParent(digAreaMarker.transform);
            centerMarker.transform.localPosition = Vector3.zero;
            centerMarker.transform.localScale = Vector3.one * 0.3f;
            Destroy(centerMarker.GetComponent<Collider>());
            centerMarker.GetComponent<Renderer>().material = mat;

            digAreaMarker.SetActive(false);
        }

        private void UpdateDigAreaMarker()
        {
            if (!hasActiveDigArea || digAreaMarker == null)
            {
                return;
            }

            // Check if robot is still digging
            if (selectedRobot == null || !selectedRobot.IsActive ||
                (selectedRobot.CurrentState != MiningRobotBase.RobotState.MovingToTarget &&
                 selectedRobot.CurrentState != MiningRobotBase.RobotState.Working))
            {
                // Robot finished or stopped - hide marker
                HideDigAreaMarker();
                return;
            }

            // Update the marker to conform to terrain
            ShowDigAreaMarker(activeDigPosition, activeDigNormal, activeDigRadius);
        }

        private void ShowDigAreaMarker(Vector3 position, Vector3 surfaceNormal, float radius)
        {
            if (digAreaMarker == null) return;

            digAreaMarker.SetActive(true);
            hasActiveDigArea = true;
            activeDigPosition = position;
            activeDigNormal = surfaceNormal;
            activeDigRadius = radius;

            // Get axes for the circle plane
            Vector3 right = Vector3.Cross(surfaceNormal, Vector3.up).normalized;
            if (right.sqrMagnitude < 0.01f)
            {
                right = Vector3.Cross(surfaceNormal, Vector3.forward).normalized;
            }
            Vector3 forward = Vector3.Cross(right, surfaceNormal).normalized;

            LineRenderer line = digAreaMarker.GetComponent<LineRenderer>();
            if (line != null)
            {
                int pointCount = line.positionCount;
                for (int i = 0; i < pointCount; i++)
                {
                    float angle = i * Mathf.PI * 2f / pointCount;
                    float x = Mathf.Cos(angle) * radius;
                    float z = Mathf.Sin(angle) * radius;

                    Vector3 planePoint = position + right * x + forward * z;

                    // Raycast to find actual terrain surface
                    Vector3 rayOrigin = planePoint + surfaceNormal * 2f;
                    Vector3 rayDir = -surfaceNormal;

                    RaycastHit hit;
                    if (Physics.Raycast(rayOrigin, rayDir, out hit, 5f, targetLayers))
                    {
                        line.SetPosition(i, hit.point + hit.normal * 0.08f);
                    }
                    else
                    {
                        line.SetPosition(i, planePoint + surfaceNormal * 0.08f);
                    }
                }
            }

            // Update center marker
            Transform centerMarker = digAreaMarker.transform.Find("DigCenter");
            if (centerMarker != null)
            {
                centerMarker.transform.position = position + surfaceNormal * 0.1f;
            }
        }

        private void HideDigAreaMarker()
        {
            hasActiveDigArea = false;
            if (digAreaMarker != null)
            {
                digAreaMarker.SetActive(false);
            }
        }

        #endregion

        #region Robot Registration

        public void RegisterRobot(MiningRobotBase robot)
        {
            if (robot == null || registeredRobots.Contains(robot)) return;

            registeredRobots.Add(robot);
            Debug.Log($"[RobotCommandSystem] Registered robot: {robot.RobotName}");

            // Subscribe to events
            robot.OnActivated += () => OnRobotActivated(robot);
            robot.OnTaskCompleted += () => OnRobotTaskCompleted(robot);
            robot.OnStateChanged += (state) => OnRobotStateChanged(robot, state);

            // Auto-select if first active robot
            if (selectedRobot == null && robot.IsActive)
            {
                SelectRobot(robot);
            }
        }

        public void UnregisterRobot(MiningRobotBase robot)
        {
            if (robot == null) return;

            registeredRobots.Remove(robot);

            if (selectedRobot == robot)
            {
                selectedRobot = null;
                selectedRobotIndex = -1;

                // Try to select another robot
                SelectFirstActiveRobot();
            }
        }

        #endregion

        #region Robot Selection

        public void SelectRobot(MiningRobotBase robot)
        {
            if (robot == null || !registeredRobots.Contains(robot)) return;

            selectedRobot = robot;
            selectedRobotIndex = registeredRobots.IndexOf(robot);

            Debug.Log($"[RobotCommandSystem] Selected robot: {robot.RobotName}");

            // Update UI
            if (statusUI != null)
            {
                statusUI.SetRobot(robot);
            }
        }

        public void CycleSelectedRobot()
        {
            if (registeredRobots.Count == 0) return;

            // Find next active robot
            int startIndex = selectedRobotIndex;
            int attempts = 0;

            do
            {
                selectedRobotIndex = (selectedRobotIndex + 1) % registeredRobots.Count;
                attempts++;

                if (registeredRobots[selectedRobotIndex].IsActive)
                {
                    SelectRobot(registeredRobots[selectedRobotIndex]);
                    return;
                }
            }
            while (attempts < registeredRobots.Count);

            // No active robots found
            selectedRobot = null;
            selectedRobotIndex = -1;
        }

        private void SelectFirstActiveRobot()
        {
            foreach (var robot in registeredRobots)
            {
                if (robot.IsActive)
                {
                    SelectRobot(robot);
                    return;
                }
            }
        }

        #endregion

        #region Commands

        public void SendDigCommand(Vector3 position, Vector3 digDirection)
        {
            if (selectedRobot == null)
            {
                Debug.LogWarning("[RobotCommandSystem] No robot selected!");
                return;
            }

            if (!selectedRobot.IsActive)
            {
                Debug.LogWarning("[RobotCommandSystem] Selected robot is not active!");
                return;
            }

            if (selectedRobot is DiggerRobot digger)
            {
                // Dig direction is opposite of surface normal (into the surface)
                Vector3 digDir = -digDirection;
                digger.CommandDigAt(position, digDir);
                Debug.Log($"[RobotCommandSystem] Sent dig command to {digger.RobotName} at {position}, direction: {digDir}");

                // Show persistent dig area marker
                ShowDigAreaMarker(position, digDirection, digger.DigRadius);
            }
            else
            {
                selectedRobot.CommandMoveTo(position);
            }
        }

        public void RecallSelectedRobot()
        {
            if (selectedRobot == null || !selectedRobot.IsActive) return;

            selectedRobot.CommandReturn();
            HideDigAreaMarker();
            Debug.Log($"[RobotCommandSystem] Recalling {selectedRobot.RobotName}");
        }

        public void StopSelectedRobot()
        {
            if (selectedRobot == null || !selectedRobot.IsActive) return;

            selectedRobot.CommandStop();
            HideDigAreaMarker();
            Debug.Log($"[RobotCommandSystem] Stopping {selectedRobot.RobotName}");
        }

        #endregion

        #region Event Handlers

        private void OnRobotActivated(MiningRobotBase robot)
        {
            Debug.Log($"[RobotCommandSystem] Robot activated: {robot.RobotName}");

            // Auto-select if no robot currently selected
            if (selectedRobot == null)
            {
                SelectRobot(robot);
            }

            // Show notification
            ShowNotification($"{robot.RobotName} is now online!");
        }

        private void OnRobotTaskCompleted(MiningRobotBase robot)
        {
            Debug.Log($"[RobotCommandSystem] Robot task completed: {robot.RobotName}");

            // Show notification
            ShowNotification($"{robot.RobotName}: Mission complete! Awaiting orders.");
        }

        private void OnRobotStateChanged(MiningRobotBase robot, MiningRobotBase.RobotState newState)
        {
            // Update UI if this is the selected robot
            if (robot == selectedRobot && statusUI != null)
            {
                statusUI.UpdateStatus();
            }
        }

        #endregion

        #region Notifications

        private void ShowNotification(string message)
        {
            Debug.Log($"[Robot Notification] {message}");

            // TODO: Show actual UI notification
            // For now, just log it
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Get all robots of a specific type.
        /// </summary>
        public List<T> GetRobotsOfType<T>() where T : MiningRobotBase
        {
            List<T> result = new List<T>();
            foreach (var robot in registeredRobots)
            {
                if (robot is T typedRobot)
                {
                    result.Add(typedRobot);
                }
            }
            return result;
        }

        /// <summary>
        /// Get the nearest active robot to a position.
        /// </summary>
        public MiningRobotBase GetNearestRobot(Vector3 position, MiningRobotBase.RobotType? typeFilter = null)
        {
            MiningRobotBase nearest = null;
            float nearestDist = float.MaxValue;

            foreach (var robot in registeredRobots)
            {
                if (!robot.IsActive) continue;
                if (typeFilter.HasValue && robot.Type != typeFilter.Value) continue;

                float dist = Vector3.Distance(position, robot.transform.position);
                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearest = robot;
                }
            }

            return nearest;
        }

        #endregion
    }
}
