using System;
using UnityEngine;

namespace UnderTheFloor.Robots
{
    /// <summary>
    /// Base class for all mining robots.
    /// Provides common functionality: state machine, energy system, movement, and modular task system.
    /// </summary>
    [RequireComponent(typeof(RobotMovement))]
    public abstract class MiningRobotBase : MonoBehaviour
    {
        #region Enums

        public enum RobotState
        {
            Offline,        // Dormant, waiting to be activated
            Idle,           // Active but waiting for commands
            MovingToTarget, // Moving to a designated location
            Working,        // Performing its primary task (digging, collecting, etc.)
            Returning,      // Returning to player or base
            LowEnergy,      // Energy critically low
            Recharging      // At charging station
        }

        public enum RobotType
        {
            Digger,         // Digs terrain, resources fall nearby
            Collector,      // Picks up resources from ground
            Transporter     // Takes resources to storage
        }

        #endregion

        #region Serialized Fields

        [Header("Robot Identity")]
        [SerializeField] protected string robotName = "Mining Robot";
        [SerializeField] protected RobotType robotType = RobotType.Digger;

        [Header("Energy System")]
        [SerializeField] protected float maxEnergy = 100f;
        [SerializeField] protected float currentEnergy = 100f;
        [SerializeField] protected float energyConsumptionRate = 1f; // Per second while working
        [SerializeField] protected float lowEnergyThreshold = 20f;
        [SerializeField] protected float criticalEnergyThreshold = 5f;

        [Header("Movement")]
        [SerializeField] protected float moveSpeed = 3.5f;
        [SerializeField] protected float rotationSpeed = 120f;
        [SerializeField] protected float stoppingDistance = 0.5f;

        [Header("Work Settings")]
        [SerializeField] protected float workRadius = 3f; // Area of effect for work
        [SerializeField] protected float workInterval = 1.5f; // Time between work actions

        [Header("Digging Settings (for mining robots)")]
        [SerializeField] protected float digPower = 1f;
        [SerializeField] protected float maxDigDepth = 10f;
        [SerializeField] protected float resourceDropRadius = 1.5f;
        protected float currentDigDepth = 0f;

        [Header("Visual Feedback")]
        [SerializeField] protected GameObject workingEffectPrefab;
        [SerializeField] protected GameObject lowEnergyEffectPrefab;
        [SerializeField] protected Light statusLight;
        [SerializeField] protected Color offlineColor = Color.gray;
        [SerializeField] protected Color idleColor = Color.green;
        [SerializeField] protected Color workingColor = Color.yellow;
        [SerializeField] protected Color lowEnergyColor = Color.red;

        [Header("Audio")]
        [SerializeField] protected AudioClip activationSound;
        [SerializeField] protected AudioClip workingSound;
        [SerializeField] protected AudioClip taskCompleteSound;
        [SerializeField] protected AudioClip lowEnergySound;

        [Header("Interaction")]
        [SerializeField] protected float interactionRange = 2f;
        [SerializeField] protected KeyCode activationKey = KeyCode.E;

        #endregion

        #region Protected Fields

        protected RobotState currentState = RobotState.Offline;
        protected RobotState previousState;

        protected RobotMovement movement;
        protected Animator animator;
        protected AudioSource audioSource;

        protected Vector3 targetPosition;
        protected Vector3 homePosition; // Where to return when done
        protected Transform playerTransform;

        protected float workTimer;
        protected bool hasTarget;

        protected GameObject currentWorkEffect;

        #endregion

        #region Events

        public event Action<RobotState> OnStateChanged;
        public event Action OnActivated;
        public event Action OnTaskCompleted;
        public event Action OnLowEnergy;
        public event Action<float> OnEnergyChanged;

        #endregion

        #region Properties

        public RobotState CurrentState => currentState;
        public RobotType Type => robotType;
        public string RobotName => robotName;
        public float CurrentEnergy => currentEnergy;
        public float MaxEnergy => maxEnergy;
        public float EnergyPercent => currentEnergy / maxEnergy;
        public bool IsActive => currentState != RobotState.Offline;
        public bool IsWorking => currentState == RobotState.Working;
        public bool HasLowEnergy => currentEnergy <= lowEnergyThreshold;
        public Vector3 TargetPosition => targetPosition;
        public float CurrentDigDepth => currentDigDepth;

        #endregion

        #region Unity Lifecycle

        protected virtual void Awake()
        {
            movement = GetComponent<RobotMovement>();
            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();

            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.spatialBlend = 1f; // 3D sound
            }

            // Everything is disabled until activated - robot starts OFFLINE
            currentState = RobotState.Offline;

            if (movement != null)
            {
                movement.enabled = false;
            }

            // Disable animator until activated (stops idle animations)
            if (animator != null)
            {
                animator.enabled = false;
            }

            // Make rigidbody kinematic until activated
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
            }

            homePosition = transform.position;
        }

        protected virtual void Start()
        {
            FindPlayer();
            UpdateStatusLight();

            if (currentState == RobotState.Offline)
            {
                SetOfflineVisuals();
            }
        }

        protected virtual void Update()
        {
            if (currentState == RobotState.Offline)
            {
                CheckForActivation();
                return;
            }

            // Update energy consumption
            if (currentState == RobotState.Working || currentState == RobotState.MovingToTarget)
            {
                ConsumeEnergy(energyConsumptionRate * Time.deltaTime);
            }

            // State machine
            switch (currentState)
            {
                case RobotState.Idle:
                    UpdateIdle();
                    break;
                case RobotState.MovingToTarget:
                    UpdateMovingToTarget();
                    break;
                case RobotState.Working:
                    UpdateWorking();
                    break;
                case RobotState.Returning:
                    UpdateReturning();
                    break;
                case RobotState.LowEnergy:
                    UpdateLowEnergy();
                    break;
                case RobotState.Recharging:
                    UpdateRecharging();
                    break;
            }

            // Update animations
            UpdateAnimations();
        }

        #endregion

        #region State Machine Updates

        protected virtual void UpdateIdle()
        {
            // Wait for commands
            // Could add idle animations or behaviors here
        }

        protected virtual void UpdateMovingToTarget()
        {
            if (movement == null || !movement.enabled) return;

            // Check if reached destination
            if (movement.HasReachedTarget)
            {
                OnReachedTarget();
            }

            // Check for low energy
            if (currentEnergy <= criticalEnergyThreshold)
            {
                ChangeState(RobotState.LowEnergy);
            }
        }

        protected virtual void UpdateWorking()
        {
            workTimer += Time.deltaTime;

            if (workTimer >= workInterval)
            {
                workTimer = 0f;
                PerformWork();
            }

            // Check for low energy
            if (currentEnergy <= criticalEnergyThreshold)
            {
                StopWorking();
                ChangeState(RobotState.LowEnergy);
            }
        }

        protected virtual void UpdateReturning()
        {
            if (movement == null || !movement.enabled) return;

            // Check if reached home/player
            if (movement.HasReachedTarget)
            {
                OnReachedHome();
            }
        }

        protected virtual void UpdateLowEnergy()
        {
            // Robot is stuck due to low energy
            // Player needs to recharge it
        }

        protected virtual void UpdateRecharging()
        {
            // Recharging logic - override in derived classes
        }

        #endregion

        #region State Changes

        public void ChangeState(RobotState newState)
        {
            if (currentState == newState) return;

            previousState = currentState;
            currentState = newState;

            Debug.Log($"[{robotName}] State changed: {previousState} -> {newState}");

            OnStateChanged?.Invoke(newState);
            UpdateStatusLight();

            // Handle state entry
            switch (newState)
            {
                case RobotState.LowEnergy:
                    OnLowEnergy?.Invoke();
                    PlaySound(lowEnergySound);
                    break;
                case RobotState.Idle:
                    if (movement != null)
                    {
                        movement.StopMoving();
                    }
                    break;
            }
        }

        #endregion

        #region Activation

        protected virtual void CheckForActivation()
        {
            if (playerTransform == null)
            {
                FindPlayer();
                return;
            }

            float distance = Vector3.Distance(transform.position, playerTransform.position);

            if (distance <= interactionRange && Input.GetKeyDown(activationKey))
            {
                Activate();
            }
        }

        public virtual void Activate()
        {
            if (currentState != RobotState.Offline) return;

            Debug.Log($"[{robotName}] Activated!");

            // Enable movement
            if (movement != null)
            {
                movement.enabled = true;
            }

            // Enable animator
            if (animator != null)
            {
                animator.enabled = true;
            }

            // Make rigidbody dynamic and reset velocity
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            // Set to idle
            ChangeState(RobotState.Idle);

            // Play activation effect
            PlaySound(activationSound);
            OnActivated?.Invoke();

            // Visual feedback
            SetActiveVisuals();

            // Register with command system
            if (RobotCommandSystem.Instance != null)
            {
                RobotCommandSystem.Instance.RegisterRobot(this);
            }
        }

        #endregion

        #region Commands

        /// <summary>
        /// Command the robot to move to a position and perform work there.
        /// </summary>
        public virtual void CommandMoveTo(Vector3 position)
        {
            if (currentState == RobotState.Offline || currentState == RobotState.LowEnergy)
            {
                Debug.LogWarning($"[{robotName}] Cannot accept commands in state: {currentState}");
                return;
            }

            targetPosition = position;
            hasTarget = true;

            if (movement != null && movement.enabled)
            {
                movement.SetDestination(position);
            }

            ChangeState(RobotState.MovingToTarget);
            Debug.Log($"[{robotName}] Moving to target: {position}");
        }

        /// <summary>
        /// Command the robot to return to the player.
        /// </summary>
        public virtual void CommandReturn()
        {
            if (currentState == RobotState.Offline) return;

            StopWorking();

            if (playerTransform != null)
            {
                homePosition = playerTransform.position;
            }

            targetPosition = homePosition;
            hasTarget = true;

            if (movement != null && movement.enabled)
            {
                movement.SetDestination(homePosition);
            }

            ChangeState(RobotState.Returning);
            Debug.Log($"[{robotName}] Returning to player");
        }

        /// <summary>
        /// Stop current task and go idle.
        /// </summary>
        public virtual void CommandStop()
        {
            if (currentState == RobotState.Offline) return;

            StopWorking();

            if (movement != null)
            {
                movement.StopMoving();
            }

            ChangeState(RobotState.Idle);
        }

        #endregion

        #region Work System (Override in derived classes)

        protected virtual void OnReachedTarget()
        {
            Debug.Log($"[{robotName}] Reached target, starting work");
            ChangeState(RobotState.Working);
            StartWorking();
        }

        protected virtual void OnReachedHome()
        {
            Debug.Log($"[{robotName}] Reached home position");
            ChangeState(RobotState.Idle);
            hasTarget = false;
            OnTaskCompleted?.Invoke();
            PlaySound(taskCompleteSound);
        }

        protected virtual void StartWorking()
        {
            workTimer = 0f;

            if (workingEffectPrefab != null)
            {
                currentWorkEffect = Instantiate(workingEffectPrefab, transform.position, Quaternion.identity, transform);
            }

            PlaySound(workingSound, true);
        }

        protected virtual void StopWorking()
        {
            if (currentWorkEffect != null)
            {
                Destroy(currentWorkEffect);
            }

            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
        }

        /// <summary>
        /// Override this in derived classes to implement specific work behavior.
        /// </summary>
        protected abstract void PerformWork();

        /// <summary>
        /// Override this to check if work at current location is complete.
        /// </summary>
        protected abstract bool IsWorkComplete();

        #endregion

        #region Energy System

        public virtual void ConsumeEnergy(float amount)
        {
            float previousEnergy = currentEnergy;
            currentEnergy = Mathf.Max(0, currentEnergy - amount);

            if (Mathf.Abs(previousEnergy - currentEnergy) > 0.1f)
            {
                OnEnergyChanged?.Invoke(currentEnergy);
            }

            // Check thresholds
            if (previousEnergy > lowEnergyThreshold && currentEnergy <= lowEnergyThreshold)
            {
                OnLowEnergy?.Invoke();
                PlaySound(lowEnergySound);
            }
        }

        public virtual void Recharge(float amount)
        {
            currentEnergy = Mathf.Min(maxEnergy, currentEnergy + amount);
            OnEnergyChanged?.Invoke(currentEnergy);

            if (currentState == RobotState.LowEnergy && currentEnergy > lowEnergyThreshold)
            {
                ChangeState(RobotState.Idle);
            }
        }

        public virtual void FullRecharge()
        {
            Recharge(maxEnergy);
        }

        #endregion

        #region Visual Feedback

        protected virtual void UpdateStatusLight()
        {
            if (statusLight == null) return;

            Color targetColor = currentState switch
            {
                RobotState.Offline => offlineColor,
                RobotState.Idle => idleColor,
                RobotState.Working => workingColor,
                RobotState.LowEnergy => lowEnergyColor,
                RobotState.Recharging => Color.cyan,
                _ => idleColor
            };

            statusLight.color = targetColor;
        }

        protected virtual void SetOfflineVisuals()
        {
            // Dim the robot, disable emissive materials, etc.
            // Override in derived classes for specific visuals
        }

        protected virtual void SetActiveVisuals()
        {
            // Enable full visuals
            // Override in derived classes for specific visuals
        }

        #endregion

        #region Animation

        protected virtual void UpdateAnimations()
        {
            if (animator == null) return;

            // Simple 3-state animation: Idle, Walking, Digging
            // Only set the parameters that control these states
            bool isWalking = movement != null && movement.enabled && movement.IsMoving;
            bool isDigging = currentState == RobotState.Working;

            // Set walking state
            SetAnimatorBoolSafe("IsWalking", isWalking);
            SetAnimatorBoolSafe("Walk", isWalking); // Alternative parameter name

            // Set digging state
            SetAnimatorBoolSafe("IsDigging", isDigging);
            SetAnimatorBoolSafe("Dig", isDigging); // Alternative parameter name
        }

        /// <summary>
        /// Safely set animator bool parameter (avoids warnings if parameter doesn't exist).
        /// </summary>
        protected void SetAnimatorBoolSafe(string paramName, bool value)
        {
            if (animator == null) return;

            // Check if parameter exists
            foreach (var param in animator.parameters)
            {
                if (param.name == paramName && param.type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool(paramName, value);
                    return;
                }
            }
        }

        /// <summary>
        /// Safely set animator float parameter (avoids warnings if parameter doesn't exist).
        /// </summary>
        protected void SetAnimatorFloatSafe(string paramName, float value)
        {
            if (animator == null) return;

            // Check if parameter exists
            foreach (var param in animator.parameters)
            {
                if (param.name == paramName && param.type == AnimatorControllerParameterType.Float)
                {
                    animator.SetFloat(paramName, value);
                    return;
                }
            }
        }

        /// <summary>
        /// Safely set animator trigger (avoids warnings if parameter doesn't exist).
        /// </summary>
        protected void SetAnimatorTriggerSafe(string paramName)
        {
            if (animator == null) return;

            // Check if parameter exists
            foreach (var param in animator.parameters)
            {
                if (param.name == paramName && param.type == AnimatorControllerParameterType.Trigger)
                {
                    animator.SetTrigger(paramName);
                    return;
                }
            }
        }

        #endregion

        #region Audio

        protected void PlaySound(AudioClip clip, bool loop = false)
        {
            if (audioSource == null || clip == null) return;

            audioSource.loop = loop;
            audioSource.clip = clip;
            audioSource.Play();
        }

        #endregion

        #region Helpers

        protected void FindPlayer()
        {
            if (playerTransform != null) return;

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
                player = GameObject.Find("Player");

            if (player != null)
                playerTransform = player.transform;
        }

        #endregion

        #region Gizmos

        protected virtual void OnDrawGizmosSelected()
        {
            // Draw work radius
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, workRadius);

            // Draw interaction range
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, interactionRange);

            // Draw target
            if (hasTarget)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, targetPosition);
                Gizmos.DrawWireSphere(targetPosition, 0.5f);
            }
        }

        #endregion
    }
}
