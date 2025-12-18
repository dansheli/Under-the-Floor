using UnityEngine;
using UnderTheFloor.DiggingV2;

namespace UnderTheFloor.Robots
{
    /// <summary>
    /// Digger robot that excavates terrain using a spiral (circular) pattern.
    /// Walks in circles around the dig area center, spiraling inward after each complete circle.
    /// Digs one layer at a time, then returns to player.
    /// </summary>
    public class DiggerRobot : MiningRobotBase
    {
        #region Serialized Fields

        [Header("Digger Settings")]
        [Tooltip("Radius of terrain to dig at target location")]
        [SerializeField] private float digRadius = 2f;

        [Tooltip("Depth of each dig action")]
        [SerializeField] private float layerDepth = 0.5f;

        [Header("Spiral Settings")]
        [Tooltip("Distance to move inward after completing each circle")]
        [SerializeField] private float spiralInwardStep = 0.5f;

        [Tooltip("Minimum radius - when reached, layer is complete")]
        [SerializeField] private float minRadius = 0.3f;

        [Header("Movement Settings")]
        [Tooltip("Distance to move along circle before each dig action")]
        [SerializeField] private float stepDistance = 1.5f;

        [Header("Tool Profile")]
        [Tooltip("Dig tool profile for this robot (optional - will create default if null)")]
        [SerializeField] private DigToolProfile robotToolProfile;

        [Header("Dig Effects")]
        [SerializeField] private ParticleSystem digParticles;
        [SerializeField] private AudioClip digSound;

        #endregion

        #region Private Fields

        private UndergroundTerrainManager terrainManager;

        // Dig mission data
        private Vector3 digAreaCenter;
        private Vector3 digDirection;
        private bool isDigging = false;
        private int successfulDigs = 0;

        // Spiral pattern state
        private Vector3 currentTarget;
        private float currentSpiralRadius;
        private float currentAngle;           // Current angle on the circle (radians)
        private float anglePerStep;           // How much angle to advance per step
        private int circleCount;              // How many complete circles done
        private float totalAngleTraversed;    // Total angle traversed in current circle

        // Perpendicular axes for the spiral plane
        private Vector3 spiralAxisX;          // First perpendicular axis
        private Vector3 spiralAxisY;          // Second perpendicular axis

        private bool needsToDigAtPosition = false;
        private float lastAdvanceTime = 0f;
        private const float MIN_TIME_BETWEEN_ADVANCES = 0.3f;
        private const float STUCK_TIMEOUT = 2f;
        private float lastMovementTime = 0f;
        private float lastRemainingDistance = float.MaxValue;

        private bool movementStartedForCurrentTarget = false;

        #endregion

        #region Properties

        public float DigRadius => digRadius;
        public float LayerDepth => layerDepth;
        public Vector3 DigDirection => digDirection;
        public int SuccessfulDigs => successfulDigs;
        public int CircleCount => circleCount;
        public float CurrentSpiralRadius => currentSpiralRadius;

        #endregion

        #region Unity Lifecycle

        protected override void Awake()
        {
            base.Awake();
            robotType = RobotType.Digger;
            robotName = "Digger Beetle";
        }

        protected override void Start()
        {
            base.Start();

            terrainManager = UndergroundTerrainManager.Instance;
            if (terrainManager == null)
            {
                terrainManager = FindObjectOfType<UndergroundTerrainManager>();
            }

            if (terrainManager == null)
            {
                Debug.LogWarning($"[{robotName}] UndergroundTerrainManager not found! Digging will not work.");
            }

            if (robotToolProfile == null)
            {
                CreateDefaultToolProfile();
            }
        }

        private void CreateDefaultToolProfile()
        {
            robotToolProfile = Resources.Load<DigToolProfile>("RobotDigTool");

            if (robotToolProfile == null)
            {
                robotToolProfile = ScriptableObject.CreateInstance<DigToolProfile>();
                robotToolProfile.toolId = "robot_digger";
                robotToolProfile.displayName = "Robot Digger";
                var fields = robotToolProfile.GetType().GetFields();
                foreach (var field in fields)
                {
                    if (field.Name.ToLower().Contains("radius"))
                    {
                        field.SetValue(robotToolProfile, 0.5f);
                    }
                    else if (field.Name.ToLower().Contains("power"))
                    {
                        field.SetValue(robotToolProfile, 1.0f);
                    }
                }
            }
        }

        #endregion

        #region Work Implementation

        protected override void StartWorking()
        {
            base.StartWorking();

            successfulDigs = 0;
            isDigging = true;

            // Initialize spiral pattern
            InitializeSpiralPattern();

            needsToDigAtPosition = true;
            lastAdvanceTime = Time.time;
            lastMovementTime = Time.time;
            lastRemainingDistance = float.MaxValue;
            movementStartedForCurrentTarget = false;

            // Set first target
            SetNextSpiralTarget();

            Debug.Log($"[{robotName}] Starting spiral dig: radius={digRadius}m, step={stepDistance}m, inwardStep={spiralInwardStep}m");
        }

        private void InitializeSpiralPattern()
        {
            // Calculate perpendicular axes based on dig direction
            // The spiral will be on a plane perpendicular to the dig direction
            Vector3 helper = Mathf.Abs(Vector3.Dot(digDirection, Vector3.forward)) < 0.9f
                ? Vector3.forward
                : Vector3.right;

            spiralAxisX = Vector3.Cross(digDirection, helper).normalized;
            spiralAxisY = Vector3.Cross(digDirection, spiralAxisX).normalized;

            // Start at the outer edge
            currentSpiralRadius = digRadius;
            circleCount = 0;
            totalAngleTraversed = 0f;

            // Calculate starting angle based on where the robot currently is
            // This makes the spiral start from the robot's entry point
            Vector3 toRobot = transform.position - digAreaCenter;
            Vector3 toRobotOnPlane = Vector3.ProjectOnPlane(toRobot, digDirection);

            // Calculate angle using atan2 for the position relative to axes
            float x = Vector3.Dot(toRobotOnPlane, spiralAxisX);
            float y = Vector3.Dot(toRobotOnPlane, spiralAxisY);
            currentAngle = Mathf.Atan2(y, x);

            // Calculate angle per step based on step distance and radius
            // Arc length = radius * angle, so angle = arc_length / radius
            UpdateAnglePerStep();

            Debug.Log($"[{robotName}] Spiral initialized: axisX={spiralAxisX}, axisY={spiralAxisY}, radius={currentSpiralRadius}m, startAngle={currentAngle * Mathf.Rad2Deg:F1}°");
        }

        private void UpdateAnglePerStep()
        {
            if (currentSpiralRadius > 0.1f)
            {
                anglePerStep = stepDistance / currentSpiralRadius;
            }
            else
            {
                anglePerStep = Mathf.PI / 4f; // 45 degrees for very small radius
            }
        }

        private void SetNextSpiralTarget()
        {
            // Calculate position on circle
            // Position = center + radius * (cos(angle) * axisX + sin(angle) * axisY)
            float x = Mathf.Cos(currentAngle) * currentSpiralRadius;
            float y = Mathf.Sin(currentAngle) * currentSpiralRadius;

            currentTarget = digAreaCenter + spiralAxisX * x + spiralAxisY * y;

            // Set movement destination only if not already moving to this target
            if (movement != null && movement.enabled && !movementStartedForCurrentTarget)
            {
                movement.SetDestination(currentTarget);
                movementStartedForCurrentTarget = true;
            }
        }

        private void AdvanceSpiralPosition()
        {
            // Advance angle around the circle
            currentAngle += anglePerStep;
            totalAngleTraversed += anglePerStep;

            // Check if we completed a full circle (2 * PI radians)
            if (totalAngleTraversed >= Mathf.PI * 2f)
            {
                // Completed a circle - move inward
                circleCount++;
                totalAngleTraversed = 0f;
                currentSpiralRadius -= spiralInwardStep;

                Debug.Log($"[{robotName}] Circle {circleCount} complete! New radius: {currentSpiralRadius:F2}m");

                // Check if we've reached the center
                if (currentSpiralRadius <= minRadius)
                {
                    CompleteLayer();
                    return;
                }

                // Recalculate angle per step for new radius
                UpdateAnglePerStep();

                // Reset angle to prevent weird jumps
                currentAngle = 0f;
            }

            // Mark that we need to start movement to new target
            movementStartedForCurrentTarget = false;

            // Set next target
            SetNextSpiralTarget();
            needsToDigAtPosition = true;
        }

        protected override void UpdateMovingToTarget()
        {
            if (movement == null || !movement.enabled) return;

            // If not digging yet (moving to dig area), use base class behavior
            if (!isDigging)
            {
                base.UpdateMovingToTarget();
                return;
            }

            // We're in dig mode but state is MovingToTarget
            ChangeState(RobotState.Working);
        }

        protected override void UpdateWorking()
        {
            if (!isDigging)
            {
                base.UpdateWorking();
                return;
            }

            // Track if robot is making progress (to detect stuck state)
            float currentRemaining = movement != null ? movement.RemainingDistance : 0f;
            if (Mathf.Abs(currentRemaining - lastRemainingDistance) > 0.05f)
            {
                lastMovementTime = Time.time;
                lastRemainingDistance = currentRemaining;
            }

            // Check if robot reached target OR is stuck
            bool reachedTarget = movement != null && movement.HasReachedTarget;
            bool isStuck = (Time.time - lastMovementTime) >= STUCK_TIMEOUT;

            // Debug: Log movement state periodically
            if (movement != null && Time.frameCount % 120 == 0)
            {
                Debug.Log($"[{robotName}] Spiral: circle={circleCount}, radius={currentSpiralRadius:F2}m, remaining={currentRemaining:F2}m, reached={reachedTarget}");
            }

            // Check if enough time has passed since last advance
            bool enoughTimePassed = Time.time - lastAdvanceTime >= MIN_TIME_BETWEEN_ADVANCES;

            if ((reachedTarget || isStuck) && enoughTimePassed)
            {
                if (isStuck && !reachedTarget)
                {
                    Debug.Log($"[{robotName}] Stuck at {currentRemaining:F2}m, forcing advance");
                }

                // Dig at current position
                if (needsToDigAtPosition)
                {
                    needsToDigAtPosition = false;
                    DigAtCurrentPosition();
                }

                // Advance to next position on spiral
                AdvanceSpiralPosition();
                lastAdvanceTime = Time.time;
                lastMovementTime = Time.time;
                lastRemainingDistance = float.MaxValue;
            }

            // Check for low energy
            if (currentEnergy <= criticalEnergyThreshold)
            {
                StopWorking();
                ChangeState(RobotState.LowEnergy);
            }
        }

        protected override void PerformWork()
        {
            // Not used - we use DigAtCurrentPosition instead
        }

        private void DigAtCurrentPosition()
        {
            if (terrainManager == null) return;

            // Dig at robot's position in the dig direction
            Vector3 digPoint = transform.position + digDirection * layerDepth;

            // Check if inside bounds
            if (!terrainManager.IsInsideBounds(digPoint))
            {
                return;
            }

            // Check if there's something to dig
            float density = terrainManager.GetDensityAt(digPoint);
            if (density <= 0)
            {
                return; // Already empty
            }

            // Dig!
            if (robotToolProfile != null)
            {
                DigResult result;
                bool success = terrainManager.TryDig(digPoint, robotToolProfile, out result);

                if (success && result.success)
                {
                    successfulDigs++;

                    // Play effects
                    if (digParticles != null)
                    {
                        digParticles.Play();
                    }
                    PlaySound(digSound);

                    // Spawn resource drops if resources were found
                    if (result.resourceAmount > 0 && result.resourceType != UndergroundResourceType.None)
                    {
                        SpawnResourceDrop(result);
                    }
                }
            }
        }

        private void SpawnResourceDrop(DigResult result)
        {
            // Use the DigWorldDropSpawner to spawn visual drops
            var dropSpawner = DigWorldDropSpawner.Instance;
            if (dropSpawner != null)
            {
                dropSpawner.SpawnDrop(result);
            }
        }

        protected override bool IsWorkComplete()
        {
            return currentSpiralRadius <= minRadius;
        }

        private void CompleteLayer()
        {
            isDigging = false;
            StopWorking();

            Debug.Log($"[{robotName}] Spiral complete! {circleCount} circles, {successfulDigs} digs. Returning to player.");

            // Return to player
            CommandReturn();
        }

        private void StopDigging()
        {
            isDigging = false;
        }

        #endregion

        #region Command Overrides

        public override void CommandMoveTo(Vector3 position)
        {
            if (isDigging)
            {
                StopDigging();
            }

            currentDigDepth = 0f;
            base.CommandMoveTo(position);
        }

        public override void CommandReturn()
        {
            if (isDigging)
            {
                StopDigging();
            }

            base.CommandReturn();
        }

        public override void CommandStop()
        {
            if (isDigging)
            {
                StopDigging();
            }

            base.CommandStop();
        }

        /// <summary>
        /// Command to dig at a specific location in a specific direction.
        /// </summary>
        public void CommandDigAt(Vector3 position, Vector3 direction)
        {
            digAreaCenter = position;
            digDirection = direction.normalized;

            // Calculate the first point on the outer edge of the dig circle
            // Robot will walk TO the edge, not to the center
            Vector3 helper = Mathf.Abs(Vector3.Dot(digDirection, Vector3.forward)) < 0.9f
                ? Vector3.forward
                : Vector3.right;

            Vector3 axisX = Vector3.Cross(digDirection, helper).normalized;

            // Calculate entry point - on the outer edge, closest to robot's current position
            Vector3 toRobot = (transform.position - position).normalized;
            Vector3 toRobotOnPlane = Vector3.ProjectOnPlane(toRobot, digDirection).normalized;

            // If robot is directly above/below, use axisX as default entry direction
            if (toRobotOnPlane.sqrMagnitude < 0.01f)
            {
                toRobotOnPlane = axisX;
            }

            // Entry point is on the outer edge, in the direction of the robot
            Vector3 entryPoint = position + toRobotOnPlane * digRadius;

            // Move to the entry point on the outer edge
            CommandMoveTo(entryPoint);
        }

        /// <summary>
        /// Legacy command - digs downward by default.
        /// </summary>
        public void CommandDigAt(Vector3 position, float? customRadius = null)
        {
            if (customRadius.HasValue)
            {
                digRadius = customRadius.Value;
            }

            CommandDigAt(position, Vector3.down);
        }

        #endregion

        #region Upgrade Methods

        public void UpgradeDigRadius(float newRadius)
        {
            digRadius = newRadius;
            Debug.Log($"[{robotName}] Dig radius upgraded to {digRadius}m");
        }

        public void UpgradeLayerDepth(float newDepth)
        {
            layerDepth = newDepth;
            Debug.Log($"[{robotName}] Layer depth upgraded to {layerDepth}m");
        }

        public void UpgradeDigPower(float newPower)
        {
            digPower = newPower;
            Debug.Log($"[{robotName}] Dig power upgraded to {digPower}");
        }

        public void UpgradeStepDistance(float newStep)
        {
            stepDistance = newStep;
            Debug.Log($"[{robotName}] Step distance upgraded to {stepDistance}m");
        }

        public void UpgradeSpiralInwardStep(float newStep)
        {
            spiralInwardStep = newStep;
            Debug.Log($"[{robotName}] Spiral inward step upgraded to {spiralInwardStep}m");
        }

        #endregion

        #region Visual Overrides

        protected override void SetOfflineVisuals()
        {
            base.SetOfflineVisuals();

            var renderers = GetComponentsInChildren<Renderer>();
            foreach (var rend in renderers)
            {
                foreach (var mat in rend.materials)
                {
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.SetColor("_EmissionColor", Color.black);
                    }
                }
            }
        }

        protected override void SetActiveVisuals()
        {
            base.SetActiveVisuals();

            var renderers = GetComponentsInChildren<Renderer>();
            foreach (var rend in renderers)
            {
                foreach (var mat in rend.materials)
                {
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.cyan * 0.5f);
                    }
                }
            }
        }

        #endregion

        #region Gizmos

        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();

            // Use FIXED digAreaCenter when digging, otherwise use robot position for preview
            Vector3 center = isDigging ? digAreaCenter : transform.position;

            // Draw dig area as a circle
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f); // Orange
            DrawGizmoCircle(center, digRadius, 32);

            // Draw current spiral radius
            if (isDigging)
            {
                Gizmos.color = new Color(0f, 1f, 0f, 0.5f); // Green
                DrawGizmoCircle(center, currentSpiralRadius, 32);
            }

            // Draw min radius (center)
            Gizmos.color = new Color(1f, 1f, 0f, 0.3f); // Yellow
            DrawGizmoCircle(center, minRadius, 16);

            // Draw dig direction
            Gizmos.color = Color.red;
            Gizmos.DrawRay(center, digDirection * 2f);

            // Draw current target
            if (isDigging)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(currentTarget, 0.3f);
                Gizmos.DrawLine(transform.position, currentTarget);

                // Draw spiral axes
                Gizmos.color = Color.cyan;
                Gizmos.DrawRay(center, spiralAxisX * 2f);
                Gizmos.color = Color.magenta;
                Gizmos.DrawRay(center, spiralAxisY * 2f);
            }
        }

        private void DrawGizmoCircle(Vector3 center, float radius, int segments)
        {
            // Get perpendicular axes for drawing
            Vector3 axisX = spiralAxisX.sqrMagnitude > 0.01f ? spiralAxisX : Vector3.right;
            Vector3 axisY = spiralAxisY.sqrMagnitude > 0.01f ? spiralAxisY : Vector3.forward;

            Vector3 prevPoint = center + axisX * radius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 point = center + axisX * Mathf.Cos(angle) * radius + axisY * Mathf.Sin(angle) * radius;
                Gizmos.DrawLine(prevPoint, point);
                prevPoint = point;
            }
        }

        #endregion
    }
}
