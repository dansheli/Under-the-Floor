using UnityEngine;

namespace UnderTheFloor.Robots
{
    /// <summary>
    /// Simple animator controller for the robot that plays animations based on state:
    /// Idle, Walk, Dig, Turn Left, Turn Right.
    /// Forces specific animations and prevents auto-transitions.
    /// </summary>
    public class SimpleRobotAnimator : MonoBehaviour
    {
        [Header("Animation State Names")]
        [SerializeField] private string idleStateName = "Idle1";
        [SerializeField] private string walkStateName = "Walk_F";
        [SerializeField] private string digStateName = "Attack1";
        [SerializeField] private string turnLeftStateName = "Turn90_L";
        [SerializeField] private string turnRightStateName = "Turn90_R";

        [Header("Turn Detection")]
        [Tooltip("Minimum angle change per second to trigger turn animation")]
        [SerializeField] private float turnThreshold = 45f;

        [Header("Settings")]
        [SerializeField] private float crossFadeDuration = 0.15f;

        [Header("References")]
        [SerializeField] private MiningRobotBase robot;

        private Animator animator;
        private string currentStateName = "";
        private string targetStateName = "";
        private float stateStartTime;
        private bool isTransitioning = false;

        // Turn detection
        private Quaternion lastRotation;
        private float currentTurnRate = 0f;
        private float turnSmoothVelocity;

        private void Awake()
        {
            // Try to find robot reference
            if (robot == null)
            {
                robot = GetComponent<MiningRobotBase>();
                if (robot == null)
                {
                    robot = GetComponentInParent<MiningRobotBase>();
                }
            }

            // Get animator
            animator = GetComponentInChildren<Animator>();
            lastRotation = transform.rotation;
        }

        private void Start()
        {
            if (animator == null)
            {
                Debug.LogWarning("[SimpleRobotAnimator] No Animator found!");
                return;
            }

            // Find the correct state names from the animator
            FindStateNames();

            // Force idle animation immediately
            targetStateName = idleStateName;
            currentStateName = idleStateName;
            animator.Play(idleStateName, 0, 0f);

            Debug.Log($"[SimpleRobotAnimator] Initialized with states: Idle={idleStateName}, Walk={walkStateName}, Dig={digStateName}, TurnL={turnLeftStateName}, TurnR={turnRightStateName}");
        }

        private void FindStateNames()
        {
            if (animator.runtimeAnimatorController == null) return;

            var clips = animator.runtimeAnimatorController.animationClips;

            foreach (var clip in clips)
            {
                string clipName = clip.name.ToLower();

                if (clipName.Contains("idle1") && !clipName.Contains("transition"))
                {
                    idleStateName = clip.name;
                }
                else if (clipName.Contains("walk_f") || (clipName == "walk"))
                {
                    walkStateName = clip.name;
                }
                else if (clipName.Contains("attack1"))
                {
                    digStateName = clip.name;
                }
                else if (clipName.Contains("turn90_l") || clipName.Contains("turn_l"))
                {
                    turnLeftStateName = clip.name;
                }
                else if (clipName.Contains("turn90_r") || clipName.Contains("turn_r"))
                {
                    turnRightStateName = clip.name;
                }
            }
        }

        private void Update()
        {
            if (robot == null || animator == null) return;

            // Calculate turn rate
            UpdateTurnRate();

            // Determine target animation based on robot state and turn rate
            string newTarget = GetTargetStateName();

            // If target changed, start transition
            if (newTarget != targetStateName)
            {
                targetStateName = newTarget;
                isTransitioning = true;
                stateStartTime = Time.time;

                // Start crossfade to new state
                animator.CrossFade(targetStateName, crossFadeDuration, 0);
            }

            // Track transition completion
            if (isTransitioning && Time.time - stateStartTime > crossFadeDuration)
            {
                currentStateName = targetStateName;
                isTransitioning = false;
            }

            // CRITICAL: Prevent automatic transitions by re-playing current state
            PreventUnwantedTransitions();
        }

        private void UpdateTurnRate()
        {
            // Calculate how much we've rotated this frame
            float angleDelta = Quaternion.Angle(lastRotation, transform.rotation);

            // Determine direction (positive = right, negative = left)
            Vector3 cross = Vector3.Cross(lastRotation * Vector3.forward, transform.forward);
            float direction = Mathf.Sign(Vector3.Dot(cross, transform.up));

            float rawTurnRate = (angleDelta / Time.deltaTime) * direction;

            // Smooth the turn rate
            currentTurnRate = Mathf.SmoothDamp(currentTurnRate, rawTurnRate, ref turnSmoothVelocity, 0.1f);

            lastRotation = transform.rotation;
        }

        private void PreventUnwantedTransitions()
        {
            if (animator == null) return;

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);

            bool inTargetState = stateInfo.IsName(targetStateName);

            if (!inTargetState)
            {
                string shortTarget = targetStateName;
                if (shortTarget.Contains("@"))
                {
                    shortTarget = shortTarget.Substring(shortTarget.LastIndexOf("@") + 1);
                }
                inTargetState = stateInfo.IsName(shortTarget);
            }

            if (!inTargetState && !isTransitioning && stateInfo.normalizedTime > 0.9f)
            {
                animator.Play(targetStateName, 0, 0f);
            }
        }

        private string GetTargetStateName()
        {
            if (!robot.IsActive)
            {
                return idleStateName;
            }

            switch (robot.CurrentState)
            {
                case MiningRobotBase.RobotState.Working:
                    return digStateName;

                case MiningRobotBase.RobotState.MovingToTarget:
                case MiningRobotBase.RobotState.Returning:
                    // Check if turning significantly
                    if (Mathf.Abs(currentTurnRate) > turnThreshold)
                    {
                        return currentTurnRate > 0 ? turnRightStateName : turnLeftStateName;
                    }
                    return walkStateName;

                case MiningRobotBase.RobotState.Idle:
                case MiningRobotBase.RobotState.Offline:
                case MiningRobotBase.RobotState.LowEnergy:
                case MiningRobotBase.RobotState.Recharging:
                default:
                    return idleStateName;
            }
        }

        private void LateUpdate()
        {
            if (animator == null || isTransitioning) return;

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);

            if (stateInfo.normalizedTime >= 0.95f && stateInfo.loop == false)
            {
                animator.Play(targetStateName, 0, 0f);
            }
        }
    }
}
