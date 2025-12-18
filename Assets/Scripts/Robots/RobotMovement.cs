using UnityEngine;

namespace UnderTheFloor.Robots
{
    /// <summary>
    /// Smooth surface-walking movement for robots - can walk on floors, walls, and ceilings like an insect.
    /// Uses direct transform manipulation for smooth movement without physics jitter.
    /// </summary>
    public class RobotMovement : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 0.8f;
        [SerializeField] private float rotationSpeed = 5f;
        [SerializeField] private float stoppingDistance = 0.8f;

        [Header("Surface Detection")]
        [SerializeField] private float surfaceCheckDistance = 3f;
        [SerializeField] private float surfaceOffset = 0.3f;
        [SerializeField] private LayerMask surfaceLayers = -1;

        [Header("Smoothing")]
        [SerializeField] private float positionSmoothSpeed = 5f;
        [SerializeField] private float normalSmoothSpeed = 3f;

        // State
        private Vector3 targetPosition;
        private bool hasTarget = false;
        private bool isMoving = false;
        private bool isOnSurface = false;

        // Surface tracking
        private Vector3 currentNormal = Vector3.up;
        private Vector3 targetNormal = Vector3.up;
        private Vector3 surfacePoint;

        // Smoothed values
        private Vector3 smoothedPosition;
        private Quaternion smoothedRotation;

        // Components
        private Collider[] selfColliders;
        private Rigidbody rb;

        // Properties
        public bool HasTarget => hasTarget;
        public bool IsMoving => isMoving;
        public bool IsOnSurface => isOnSurface;
        public Vector3 TargetPosition => targetPosition;
        public Vector3 SurfaceNormal => currentNormal;
        public float MoveSpeed { get => moveSpeed; set => moveSpeed = value; }
        public float RemainingDistance => hasTarget ? Vector3.Distance(surfacePoint, targetPosition) : 0f;
        public bool HasReachedTarget => hasTarget && RemainingDistance <= stoppingDistance;

        private void Awake()
        {
            selfColliders = GetComponentsInChildren<Collider>();
            smoothedPosition = transform.position;
            smoothedRotation = transform.rotation;
            surfacePoint = transform.position;

            // Disable rigidbody physics - we'll move manually
            rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        private void Start()
        {
            // Force slower speed (override Inspector value if too high)
            if (moveSpeed > 0.8f)
            {
                moveSpeed = 0.8f;
            }

            // Initial surface detection
            FindSurfaceUnderRobot();
        }

        private void Update()
        {
            // Force slow speed every frame (override Inspector)
            moveSpeed = 0.4f;

            // Smooth the normal
            currentNormal = Vector3.Slerp(currentNormal, targetNormal, Time.deltaTime * normalSmoothSpeed);

            if (hasTarget && isMoving)
            {
                if (HasReachedTarget)
                {
                    StopMoving();
                }
                else
                {
                    MoveTowardsTarget();
                }
            }
            else
            {
                // Not moving - just find surface below us
                FindSurfaceUnderRobot();
            }

            // Always stick to surface
            StickToSurface();

            // Apply smoothed values
            ApplySmoothedTransform();
        }

        #region Public Methods

        public void SetDestination(Vector3 position)
        {
            targetPosition = position;
            hasTarget = true;
            isMoving = true;
            Debug.Log($"[RobotMovement] Moving to {position}");
        }

        public void StopMoving()
        {
            isMoving = false;
        }

        public void ClearTarget()
        {
            hasTarget = false;
            isMoving = false;
        }

        #endregion

        #region Surface Detection

        private void FindSurfaceUnderRobot()
        {
            // Find surface directly under the robot (when idle)
            Vector3[] directions = new Vector3[]
            {
                -currentNormal,
                -transform.up,
                Vector3.down,
            };

            foreach (var dir in directions)
            {
                Vector3 origin = transform.position - dir * 0.5f;

                if (Physics.Raycast(origin, dir, out RaycastHit hit, surfaceCheckDistance, surfaceLayers))
                {
                    if (!IsSelfCollider(hit.collider))
                    {
                        isOnSurface = true;
                        surfacePoint = hit.point;
                        targetNormal = hit.normal;
                        return;
                    }
                }
            }

            isOnSurface = false;
        }

        private void StickToSurface()
        {
            if (!isOnSurface) return;

            // Calculate where we should be (on surface + offset)
            Vector3 targetPos = surfacePoint + currentNormal * surfaceOffset;

            // Smoothly move to target position
            smoothedPosition = Vector3.Lerp(smoothedPosition, targetPos, Time.deltaTime * positionSmoothSpeed);

            // Calculate rotation to align with surface
            Vector3 forward = transform.forward;

            // Project forward onto surface plane
            forward = Vector3.ProjectOnPlane(forward, currentNormal);
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.ProjectOnPlane(Vector3.forward, currentNormal);
            }
            forward.Normalize();

            Quaternion targetRot = Quaternion.LookRotation(forward, currentNormal);
            smoothedRotation = Quaternion.Slerp(smoothedRotation, targetRot, Time.deltaTime * rotationSpeed);
        }

        #endregion

        #region Movement

        private void MoveTowardsTarget()
        {
            // Direction to target
            Vector3 toTarget = targetPosition - surfacePoint;

            // Project onto surface plane for movement direction
            Vector3 moveDir = Vector3.ProjectOnPlane(toTarget, currentNormal);

            if (moveDir.sqrMagnitude < 0.01f)
            {
                // Target is directly above/below - move toward it anyway
                moveDir = toTarget;
            }
            moveDir.Normalize();

            // Rotate to face movement direction
            if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, currentNormal);
                smoothedRotation = Quaternion.Slerp(smoothedRotation, targetRot, Time.deltaTime * rotationSpeed * 2f);
            }

            // Move along surface
            float angle = Vector3.Angle(transform.forward, moveDir);
            float speedMultiplier = angle < 60f ? 1f : 0.3f;

            // Calculate movement
            Vector3 movement = moveDir * moveSpeed * speedMultiplier * Time.deltaTime;
            Vector3 newSurfacePoint = surfacePoint + movement;

            // Find surface at new position
            bool foundSurface = false;

            // 1. Try to find surface in current normal direction (continuing on same surface)
            Vector3 rayOrigin = newSurfacePoint + currentNormal * 1.5f;
            if (Physics.Raycast(rayOrigin, -currentNormal, out RaycastHit hit, 3f, surfaceLayers))
            {
                if (!IsSelfCollider(hit.collider))
                {
                    surfacePoint = hit.point;
                    targetNormal = hit.normal;
                    isOnSurface = true;
                    foundSurface = true;
                }
            }

            // 2. If no surface found, check for wall in front (climbing transition)
            if (!foundSurface)
            {
                if (Physics.Raycast(surfacePoint + currentNormal * 0.3f, moveDir, out hit, 1.5f, surfaceLayers))
                {
                    if (!IsSelfCollider(hit.collider))
                    {
                        surfacePoint = hit.point;
                        targetNormal = hit.normal;
                        isOnSurface = true;
                        foundSurface = true;
                    }
                }
            }

            // 3. Try finding surface below the new position (going over edge)
            if (!foundSurface)
            {
                Vector3 edgeCheck = newSurfacePoint + moveDir * 0.3f;
                if (Physics.Raycast(edgeCheck + Vector3.up * 0.5f, Vector3.down, out hit, 3f, surfaceLayers))
                {
                    if (!IsSelfCollider(hit.collider))
                    {
                        surfacePoint = hit.point;
                        targetNormal = hit.normal;
                        isOnSurface = true;
                        foundSurface = true;
                    }
                }
            }

            // 4. If still no surface, just move the point (temporary)
            if (!foundSurface)
            {
                surfacePoint = newSurfacePoint;
            }

            // Check for wall ahead for early transition
            CheckForWallAhead(moveDir);
        }

        private void CheckForWallAhead(Vector3 moveDir)
        {
            // Look ahead for walls to start climbing
            Vector3 checkOrigin = surfacePoint + currentNormal * 0.3f;

            if (Physics.Raycast(checkOrigin, moveDir, out RaycastHit hit, 0.8f, surfaceLayers))
            {
                if (!IsSelfCollider(hit.collider))
                {
                    float angleDiff = Vector3.Angle(hit.normal, currentNormal);
                    if (angleDiff > 30f)
                    {
                        // Wall ahead - start transitioning normal
                        targetNormal = Vector3.Slerp(targetNormal, hit.normal, Time.deltaTime * normalSmoothSpeed * 2f);
                    }
                }
            }
        }

        private void ApplySmoothedTransform()
        {
            transform.position = smoothedPosition;
            transform.rotation = smoothedRotation;
        }

        #endregion

        #region Helpers

        private bool IsSelfCollider(Collider col)
        {
            if (selfColliders == null) return false;
            foreach (var c in selfColliders)
            {
                if (c == col) return true;
            }
            return false;
        }

        #endregion

        #region Gizmos

        private void OnDrawGizmosSelected()
        {
            if (hasTarget)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(transform.position, targetPosition);
                Gizmos.DrawWireSphere(targetPosition, stoppingDistance);
            }

            Gizmos.color = Color.cyan;
            Gizmos.DrawRay(transform.position, currentNormal);

            if (isOnSurface)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(surfacePoint, 0.15f);
            }
        }

        #endregion
    }
}
