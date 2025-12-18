using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace UnderTheFloor.Energy
{
    /// <summary>
    /// EnergyUI displays the energy HUD.
    /// IMPORTANT: This UI should exist as a STATIC element in the scene (under HUDCanvas or similar).
    /// The script only UPDATES the existing display - it does NOT create the UI structure.
    /// Use "UnderTheFloor/Setup/Create Static Machine UI" in the Editor to create the HUD structure.
    /// </summary>
    public class EnergyUI : MonoBehaviour
    {
        [Header("Static UI References")]
        [Tooltip("Reference to the main EnergyHUD panel (should exist in scene)")]
        [SerializeField] private GameObject energyHUD;
        [SerializeField] private Slider energyBar;
        [SerializeField] private Image energyFill;
        [SerializeField] private TextMeshProUGUI energyText;
        [SerializeField] private TextMeshProUGUI energyPercentText;

        [Header("Status Indicators")]
        [SerializeField] private GameObject lowEnergyWarning;
        [SerializeField] private GameObject noEnergyWarning;
        [SerializeField] private TextMeshProUGUI netRateText;

        [Header("Colors")]
        [SerializeField] private Color fullColor = Color.green;
        [SerializeField] private Color mediumColor = Color.yellow;
        [SerializeField] private Color lowColor = Color.red;
        [SerializeField] private float lowThreshold = 0.2f;
        [SerializeField] private float mediumThreshold = 0.5f;

        [Header("Animation")]
        [SerializeField] private bool pulseOnLow = true;
        [SerializeField] private float pulseSpeed = 2f;

        public static EnergyUI Instance { get; private set; }

        private EnergyManager energyManager;
        private bool isLowEnergy = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            Debug.Log("[EnergyUI] Start() - Using static HUD approach");

            // Validate static references
            ValidateReferences();

            // Ensure EnergyManager exists
            if (EnergyManager.Instance == null)
            {
                var energyManagerObj = new GameObject("EnergyManager");
                energyManagerObj.AddComponent<EnergyManager>();
                Debug.Log("[EnergyUI] Created EnergyManager");
            }

            energyManager = EnergyManager.Instance;

            if (energyManager != null)
            {
                energyManager.OnEnergyChanged += UpdateEnergyDisplay;
                energyManager.OnLowEnergy += OnLowEnergy;
                energyManager.OnEnergyDepleted += OnEnergyDepleted;
                energyManager.OnEnergyRestored += OnEnergyRestored;

                // Initial update
                UpdateEnergyDisplay(energyManager.CurrentEnergy, energyManager.MaxEnergy);
            }

            // Hide warnings initially
            if (lowEnergyWarning != null) lowEnergyWarning.SetActive(false);
            if (noEnergyWarning != null) noEnergyWarning.SetActive(false);

            Debug.Log("[EnergyUI] Initialization complete");
        }

        /// <summary>
        /// Validates that all required references are assigned.
        /// If references are missing, attempts to find them by name.
        /// </summary>
        private void ValidateReferences()
        {
            // Try to find energyHUD if not assigned
            if (energyHUD == null)
            {
                var canvas = GetComponentInParent<Canvas>();
                if (canvas != null)
                {
                    var hud = canvas.transform.Find("EnergyHUD");
                    if (hud != null)
                    {
                        energyHUD = hud.gameObject;
                        Debug.Log("[EnergyUI] Found EnergyHUD via search");
                    }
                }
            }

            if (energyHUD == null)
            {
                Debug.LogWarning("[EnergyUI] energyHUD is NOT assigned! Energy display will not work. Use 'UnderTheFloor/Setup/Create Static Machine UI' to create it.");
                return;
            }

            // Try to find other references
            if (energyBar == null)
                energyBar = FindChildComponent<Slider>(energyHUD.transform, "EnergyBar");

            if (energyFill == null)
            {
                var fill = FindChildRecursive(energyHUD.transform, "Fill");
                if (fill != null) energyFill = fill.GetComponent<Image>();
            }

            if (energyText == null)
                energyText = FindChildComponent<TextMeshProUGUI>(energyHUD.transform, "EnergyText");

            if (energyPercentText == null)
                energyPercentText = FindChildComponent<TextMeshProUGUI>(energyHUD.transform, "EnergyPercentText");

            if (lowEnergyWarning == null)
            {
                var warning = FindChildRecursive(energyHUD.transform, "LowEnergyWarning");
                if (warning != null) lowEnergyWarning = warning.gameObject;
            }

            if (noEnergyWarning == null)
            {
                var warning = FindChildRecursive(energyHUD.transform, "NoEnergyWarning");
                if (warning != null) noEnergyWarning = warning.gameObject;
            }

            if (netRateText == null)
                netRateText = FindChildComponent<TextMeshProUGUI>(energyHUD.transform, "NetRateText");

            Debug.Log($"[EnergyUI] References validated - HUD: {energyHUD != null}, Bar: {energyBar != null}, Fill: {energyFill != null}, Text: {energyText != null}");
        }

        private Transform FindChildRecursive(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found != null) return found;

            foreach (Transform child in parent)
            {
                var result = FindChildRecursive(child, name);
                if (result != null) return result;
            }
            return null;
        }

        private T FindChildComponent<T>(Transform parent, string name) where T : Component
        {
            var found = FindChildRecursive(parent, name);
            return found?.GetComponent<T>();
        }

        private void OnDestroy()
        {
            if (energyManager != null)
            {
                energyManager.OnEnergyChanged -= UpdateEnergyDisplay;
                energyManager.OnLowEnergy -= OnLowEnergy;
                energyManager.OnEnergyDepleted -= OnEnergyDepleted;
                energyManager.OnEnergyRestored -= OnEnergyRestored;
            }
        }

        private void Update()
        {
            // Pulse effect when low on energy
            if (isLowEnergy && pulseOnLow && energyFill != null)
            {
                float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) / 2f;
                Color baseColor = GetEnergyColor(energyManager?.EnergyPercent ?? 0);
                energyFill.color = Color.Lerp(baseColor, Color.white, pulse * 0.3f);
            }

            // Update net rate display
            if (netRateText != null && energyManager != null)
            {
                float netRate = energyManager.GetNetEnergyRate();
                string sign = netRate >= 0 ? "+" : "";
                netRateText.text = $"{sign}{netRate:F1}/s";
                netRateText.color = netRate >= 0 ? Color.green : Color.red;
            }
        }

        private void UpdateEnergyDisplay(float current, float max)
        {
            float percent = max > 0 ? current / max : 0;

            // Update bar
            if (energyBar != null)
            {
                energyBar.value = percent;
            }

            // Update fill color
            if (energyFill != null)
            {
                energyFill.color = GetEnergyColor(percent);
            }

            // Update text
            if (energyText != null)
            {
                energyText.text = $"{current:F0}/{max:F0}";
            }

            if (energyPercentText != null)
            {
                energyPercentText.text = $"{percent * 100:F0}%";
            }

            // Update low energy state
            isLowEnergy = percent <= lowThreshold;
        }

        private Color GetEnergyColor(float percent)
        {
            if (percent <= lowThreshold)
            {
                return lowColor;
            }
            else if (percent <= mediumThreshold)
            {
                return mediumColor;
            }
            else
            {
                return fullColor;
            }
        }

        private void OnLowEnergy()
        {
            isLowEnergy = true;

            if (lowEnergyWarning != null)
            {
                lowEnergyWarning.SetActive(true);
            }
        }

        private void OnEnergyDepleted()
        {
            if (noEnergyWarning != null)
            {
                noEnergyWarning.SetActive(true);
            }

            if (lowEnergyWarning != null)
            {
                lowEnergyWarning.SetActive(false);
            }
        }

        private void OnEnergyRestored()
        {
            if (noEnergyWarning != null)
            {
                noEnergyWarning.SetActive(false);
            }

            // Re-evaluate low energy state
            if (energyManager != null && energyManager.IsLowEnergy)
            {
                if (lowEnergyWarning != null)
                {
                    lowEnergyWarning.SetActive(true);
                }
            }
            else
            {
                isLowEnergy = false;
                if (lowEnergyWarning != null)
                {
                    lowEnergyWarning.SetActive(false);
                }
            }
        }

        public void ShowHUD()
        {
            if (energyHUD != null)
            {
                energyHUD.SetActive(true);
            }
        }

        public void HideHUD()
        {
            if (energyHUD != null)
            {
                energyHUD.SetActive(false);
            }
        }

        public void ToggleHUD()
        {
            if (energyHUD != null)
            {
                energyHUD.SetActive(!energyHUD.activeSelf);
            }
        }
    }
}
