using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace UnderTheFloor.Robots
{
    /// <summary>
    /// UI panel showing the selected robot's status.
    /// </summary>
    public class RobotStatusUI : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Panel")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Robot Info")]
        [SerializeField] private TextMeshProUGUI robotNameText;
        [SerializeField] private TextMeshProUGUI robotTypeText;
        [SerializeField] private Image robotIcon;

        [Header("Status")]
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private Image statusIcon;
        [SerializeField] private Color offlineColor = Color.gray;
        [SerializeField] private Color idleColor = Color.green;
        [SerializeField] private Color workingColor = Color.yellow;
        [SerializeField] private Color movingColor = Color.cyan;
        [SerializeField] private Color lowEnergyColor = Color.red;

        [Header("Energy Bar")]
        [SerializeField] private Slider energySlider;
        [SerializeField] private Image energyFill;
        [SerializeField] private TextMeshProUGUI energyText;
        [SerializeField] private Gradient energyGradient;

        [Header("Task Info")]
        [SerializeField] private TextMeshProUGUI taskText;
        [SerializeField] private Slider taskProgressSlider;

        [Header("Controls Hint")]
        [SerializeField] private TextMeshProUGUI controlsHintText;
        [SerializeField] private string controlsTemplate = "[RMB] Command | [R] Recall | [X] Stop | [Tab] Cycle";

        [Header("Animation")]
        [SerializeField] private float fadeSpeed = 5f;
        [SerializeField] private float showDelay = 0.5f;

        #endregion

        #region Private Fields

        private MiningRobotBase currentRobot;
        private float targetAlpha = 0f;
        private bool isShowing = false;

        #endregion

        #region Unity Lifecycle

        private void Start()
        {
            // Initialize gradient if not set
            if (energyGradient == null)
            {
                energyGradient = new Gradient();
                energyGradient.SetKeys(
                    new GradientColorKey[] {
                        new GradientColorKey(Color.red, 0f),
                        new GradientColorKey(Color.yellow, 0.3f),
                        new GradientColorKey(Color.green, 0.6f)
                    },
                    new GradientAlphaKey[] {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(1f, 1f)
                    }
                );
            }

            // Set controls hint
            if (controlsHintText != null)
            {
                controlsHintText.text = controlsTemplate;
            }

            // Hide initially
            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }
        }

        private void Update()
        {
            // Animate alpha
            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, Time.deltaTime * fadeSpeed);
            }

            // Update continuous values
            if (currentRobot != null && isShowing)
            {
                UpdateEnergyDisplay();
            }
        }

        #endregion

        #region Public Methods

        public void SetRobot(MiningRobotBase robot)
        {
            // Unsubscribe from old robot
            if (currentRobot != null)
            {
                currentRobot.OnStateChanged -= OnRobotStateChanged;
                currentRobot.OnEnergyChanged -= OnEnergyChanged;
            }

            currentRobot = robot;

            if (robot == null)
            {
                Hide();
                return;
            }

            // Subscribe to events
            robot.OnStateChanged += OnRobotStateChanged;
            robot.OnEnergyChanged += OnEnergyChanged;

            // Show panel
            Show();

            // Update all displays
            UpdateRobotInfo();
            UpdateStatus();
            UpdateEnergyDisplay();
            UpdateTaskInfo();
        }

        public void Show()
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }

            targetAlpha = 1f;
            isShowing = true;
        }

        public void Hide()
        {
            targetAlpha = 0f;
            isShowing = false;

            // Delay actual hide for fade
            Invoke(nameof(HidePanel), 0.5f);
        }

        private void HidePanel()
        {
            if (!isShowing && panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        public void UpdateStatus()
        {
            if (currentRobot == null) return;

            // Update status text and color
            string statusStr = GetStatusString(currentRobot.CurrentState);
            Color statusColor = GetStatusColor(currentRobot.CurrentState);

            if (statusText != null)
            {
                statusText.text = statusStr;
                statusText.color = statusColor;
            }

            if (statusIcon != null)
            {
                statusIcon.color = statusColor;
            }

            UpdateTaskInfo();
        }

        #endregion

        #region Private Methods

        private void UpdateRobotInfo()
        {
            if (currentRobot == null) return;

            if (robotNameText != null)
            {
                robotNameText.text = currentRobot.RobotName;
            }

            if (robotTypeText != null)
            {
                robotTypeText.text = currentRobot.Type.ToString();
            }
        }

        private void UpdateEnergyDisplay()
        {
            if (currentRobot == null) return;

            float energyPercent = currentRobot.EnergyPercent;

            if (energySlider != null)
            {
                energySlider.value = energyPercent;
            }

            if (energyFill != null && energyGradient != null)
            {
                energyFill.color = energyGradient.Evaluate(energyPercent);
            }

            if (energyText != null)
            {
                energyText.text = $"{currentRobot.CurrentEnergy:F0}/{currentRobot.MaxEnergy:F0}";
            }
        }

        private void UpdateTaskInfo()
        {
            if (currentRobot == null) return;

            if (taskText != null)
            {
                taskText.text = GetTaskDescription(currentRobot);
            }

            // Update progress for digger robots
            if (currentRobot is DiggerRobot digger && taskProgressSlider != null)
            {
                if (currentRobot.CurrentState == MiningRobotBase.RobotState.Working)
                {
                    taskProgressSlider.gameObject.SetActive(true);
                    // Calculate progress based on dig depth
                    // This is a simplified version - could be improved
                    taskProgressSlider.value = digger.CurrentDigDepth / 5f; // Assuming max 5m
                }
                else
                {
                    taskProgressSlider.gameObject.SetActive(false);
                }
            }
        }

        private string GetStatusString(MiningRobotBase.RobotState state)
        {
            return state switch
            {
                MiningRobotBase.RobotState.Offline => "OFFLINE",
                MiningRobotBase.RobotState.Idle => "IDLE - Awaiting Orders",
                MiningRobotBase.RobotState.MovingToTarget => "MOVING TO TARGET",
                MiningRobotBase.RobotState.Working => "WORKING",
                MiningRobotBase.RobotState.Returning => "RETURNING",
                MiningRobotBase.RobotState.LowEnergy => "LOW ENERGY!",
                MiningRobotBase.RobotState.Recharging => "RECHARGING",
                _ => state.ToString()
            };
        }

        private Color GetStatusColor(MiningRobotBase.RobotState state)
        {
            return state switch
            {
                MiningRobotBase.RobotState.Offline => offlineColor,
                MiningRobotBase.RobotState.Idle => idleColor,
                MiningRobotBase.RobotState.MovingToTarget => movingColor,
                MiningRobotBase.RobotState.Working => workingColor,
                MiningRobotBase.RobotState.Returning => movingColor,
                MiningRobotBase.RobotState.LowEnergy => lowEnergyColor,
                MiningRobotBase.RobotState.Recharging => Color.cyan,
                _ => Color.white
            };
        }

        private string GetTaskDescription(MiningRobotBase robot)
        {
            switch (robot.CurrentState)
            {
                case MiningRobotBase.RobotState.Offline:
                    return "System offline - Activate to begin";

                case MiningRobotBase.RobotState.Idle:
                    return "Ready for commands";

                case MiningRobotBase.RobotState.MovingToTarget:
                    float distance = Vector3.Distance(robot.transform.position, robot.TargetPosition);
                    return $"Moving to target ({distance:F1}m away)";

                case MiningRobotBase.RobotState.Working:
                    if (robot is DiggerRobot digger)
                    {
                        return $"Digging... ({digger.SuccessfulDigs} digs)";
                    }
                    return "Working...";

                case MiningRobotBase.RobotState.Returning:
                    return "Returning to player";

                case MiningRobotBase.RobotState.LowEnergy:
                    return "Energy depleted! Needs recharge";

                case MiningRobotBase.RobotState.Recharging:
                    return $"Recharging... {robot.EnergyPercent * 100:F0}%";

                default:
                    return "";
            }
        }

        #endregion

        #region Event Handlers

        private void OnRobotStateChanged(MiningRobotBase.RobotState newState)
        {
            UpdateStatus();
        }

        private void OnEnergyChanged(float newEnergy)
        {
            UpdateEnergyDisplay();
        }

        #endregion

        #region Cleanup

        private void OnDestroy()
        {
            if (currentRobot != null)
            {
                currentRobot.OnStateChanged -= OnRobotStateChanged;
                currentRobot.OnEnergyChanged -= OnEnergyChanged;
            }
        }

        #endregion
    }
}
