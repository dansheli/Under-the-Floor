using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;
using UnderTheFloor.Interaction;
using UnderTheFloor.Crafting;
using UnderTheFloor.Economy;
using UnderTheFloor.DiggingV2;

namespace UnderTheFloor.Machines
{
    public class UpgradeStation : MonoBehaviour, IInteractable
    {
        [Header("Station Settings")]
        [SerializeField] private string stationName = "Upgrade Station";
        [SerializeField] private bool createDefaultUpgrades = true;

        [Header("DEV Settings")]
        [Tooltip("When true, all upgrades start at Level 0 on Play, ignoring saved data. Use for testing/balancing.")]
        [SerializeField] private bool forceResetUpgradesOnStart = true;

        [Header("Upgrade Trees")]
        [SerializeField] private List<UpgradeTree> availableTrees = new List<UpgradeTree>();

        // Runtime upgrades (in-memory, no ScriptableObjects needed)
        private List<RuntimeUpgrade> runtimeUpgrades = new List<RuntimeUpgrade>();
        public IReadOnlyList<RuntimeUpgrade> RuntimeUpgrades => runtimeUpgrades;

        [Header("Visual Feedback")]
        [SerializeField] private GameObject highlightEffect;
        [SerializeField] private Light[] panelLights;
        [SerializeField] private Color idleColor = Color.cyan;
        [SerializeField] private Color activeColor = Color.green;
        [SerializeField] private ParticleSystem upgradeParticles;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip openSound;
        [SerializeField] private AudioClip upgradeSound;
        [SerializeField] private AudioClip errorSound;

        // State
        private bool isOpen = false;
        private Dictionary<string, int> upgradeLevels = new Dictionary<string, int>();

        // Cached references for upgrades
        private Light cachedPlayerLight;
        private bool playerLightSearched = false;

        // Events
        public UnityAction OnStationOpened;
        public UnityAction OnStationClosed;
        public UnityAction<UpgradeNode> OnUpgradeApplied;
        public UnityAction<UpgradeNode> OnUpgradeFailed;

        public static UpgradeStation Instance { get; private set; }
        public static UpgradeStation CurrentStation { get; private set; }

        // Properties
        public bool CanInteract => true;
        public bool IsOpen => isOpen;
        public string StationName => stationName;
        public IReadOnlyList<UpgradeTree> AvailableTrees => availableTrees;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                }
            }

            // Always create default runtime upgrades if enabled
            if (createDefaultUpgrades)
            {
                CreateDefaultRuntimeUpgrades();
                Debug.Log($"[UpgradeStation] Initialized with {runtimeUpgrades.Count} runtime upgrades");
            }

            // === DEV MODE: Force reset to level 0 ===
            if (forceResetUpgradesOnStart)
            {
                DevForceResetAllUpgradesToLevelZero();
            }
            else
            {
                // Normal path: load saved progress
                LoadUpgradeProgress();
                LoadRuntimeUpgradeLevels();
            }

            // Log initial state for debugging
            LogAllRuntimeUpgradeStates("[UpgradeStation] Awake complete");
        }

        private void Start()
        {
            SetPanelLights(idleColor);

            // Apply effects in Start() when other systems are initialized
            if (forceResetUpgradesOnStart)
            {
                // DEV MODE: Apply base-level (level 0) effects
                StartCoroutine(ApplyBaseLevelEffectsWithRetry());
            }
            else
            {
                // Normal path: Apply loaded upgrade effects
                StartCoroutine(ApplyUpgradeEffectsWithRetry());
            }
        }

        private System.Collections.IEnumerator ApplyBaseLevelEffectsWithRetry()
        {
            // Wait one frame to let all systems initialize
            yield return null;

            // Apply base-level effects
            ApplyBaseLevelEffectsForAllUpgrades();

            // Retry after a short delay to catch any late-initializing systems
            yield return new WaitForSeconds(0.5f);

            // Second pass
            ApplyBaseLevelEffectsForAllUpgrades();

            LogAllRuntimeUpgradeStates("[UpgradeStation] Start complete (DEV MODE)");
        }

        private System.Collections.IEnumerator ApplyUpgradeEffectsWithRetry()
        {
            // Wait one frame to let all systems initialize
            yield return null;

            // Try to apply effects
            ApplyAllLoadedUpgradeEffects();

            // If some systems were null, try again after a short delay
            yield return new WaitForSeconds(0.5f);

            // Second pass to catch any late-initializing systems
            ApplyAllLoadedUpgradeEffects();
        }

        private void CreateDefaultRuntimeUpgrades()
        {
            Debug.Log("[UpgradeStation] Creating default runtime upgrades (Balance V1)...");

            // ==================== DIG SPEED ====================
            // Multipliers: L0=1.0x, L1=1.25x, L2=1.5x, L3=1.8x
            // Costs: L0->L1=80, L1->L2=220, L2->L3=500
            runtimeUpgrades.Add(new RuntimeUpgrade
            {
                upgradeId = "dig_speed",
                upgradeName = "Dig Speed",
                description = "Increases digging speed, letting you excavate faster.",
                category = UpgradeCategory.Player,
                upgradeType = UpgradeType.DigSpeed,
                maxLevel = 3,
                currentLevel = 0,
                // Balance V1: Explicit per-level arrays
                valuesPerLevel = new float[] { 1.0f, 1.25f, 1.5f, 1.8f },
                creditCostsPerLevel = new int[] { 80, 220, 500 }, // Cost to go FROM level index TO next
                // Legacy fallback
                baseValue = 1.0f,
                valuePerLevel = 0.25f,
                baseCreditCost = 80,
                creditCostMultiplier = 2.0f,
                baseCosts = new List<ResourceRequirement>()
            });

            // ==================== BACKPACK / INVENTORY SIZE ====================
            // Slots: L0=20, L1=30, L2=40, L3=50
            // Costs: L0->L1=100, L1->L2=250, L2->L3=600
            runtimeUpgrades.Add(new RuntimeUpgrade
            {
                upgradeId = "inventory_size",
                upgradeName = "Backpack",
                description = "Expands your inventory capacity for carrying more resources.",
                category = UpgradeCategory.Player,
                upgradeType = UpgradeType.InventorySize,
                maxLevel = 3,
                currentLevel = 0,
                // Balance V1: Explicit per-level arrays
                valuesPerLevel = new float[] { 20f, 30f, 40f, 50f },
                creditCostsPerLevel = new int[] { 100, 250, 600 },
                // Legacy fallback
                baseValue = 20f,
                valuePerLevel = 10f,
                baseCreditCost = 100,
                creditCostMultiplier = 2.0f,
                baseCosts = new List<ResourceRequirement>()
            });

            // ==================== LIGHT RADIUS ====================
            // Radius: L0=8m, L1=11m, L2=15m
            // Costs: L0->L1=60, L1->L2=180
            runtimeUpgrades.Add(new RuntimeUpgrade
            {
                upgradeId = "light_radius",
                upgradeName = "Light Radius",
                description = "Increases the range of your helmet light for better visibility underground.",
                category = UpgradeCategory.Player,
                upgradeType = UpgradeType.LightRadius,
                maxLevel = 2,
                currentLevel = 0,
                // Balance V1: Explicit per-level arrays
                valuesPerLevel = new float[] { 8f, 11f, 15f },
                creditCostsPerLevel = new int[] { 60, 180 },
                // Legacy fallback
                baseValue = 8f,
                valuePerLevel = 3.5f,
                baseCreditCost = 60,
                creditCostMultiplier = 3.0f,
                baseCosts = new List<ResourceRequirement>()
            });

            // ==================== MOVE SPEED ====================
            // Speed: L0=5, L1=6, L2=7
            // Costs: L0->L1=150, L1->L2=400
            runtimeUpgrades.Add(new RuntimeUpgrade
            {
                upgradeId = "move_speed",
                upgradeName = "Move Speed",
                description = "Increases your movement speed.",
                category = UpgradeCategory.Player,
                upgradeType = UpgradeType.MoveSpeed,
                maxLevel = 2,
                currentLevel = 0,
                // Balance V1: Explicit per-level arrays
                valuesPerLevel = new float[] { 5f, 6f, 7f },
                creditCostsPerLevel = new int[] { 150, 400 },
                // Legacy fallback
                baseValue = 5f,
                valuePerLevel = 1f,
                baseCreditCost = 150,
                creditCostMultiplier = 2.5f,
                baseCosts = new List<ResourceRequirement>()
            });

            // ==================== ENERGY CAPACITY ====================
            // Capacity: L0=100, L1=150, L2=200
            // Costs: L0->L1=120, L1->L2=300
            runtimeUpgrades.Add(new RuntimeUpgrade
            {
                upgradeId = "energy_capacity",
                upgradeName = "Energy Capacity",
                description = "Increases maximum energy storage.",
                category = UpgradeCategory.Energy,
                upgradeType = UpgradeType.EnergyCapacity,
                maxLevel = 2,
                currentLevel = 0,
                // Balance V1: Explicit per-level arrays
                valuesPerLevel = new float[] { 100f, 150f, 200f },
                creditCostsPerLevel = new int[] { 120, 300 },
                // Legacy fallback
                baseValue = 100f,
                valuePerLevel = 50f,
                baseCreditCost = 120,
                creditCostMultiplier = 2.5f,
                baseCosts = new List<ResourceRequirement>()
            });

            // ==================== TOOL TIER ====================
            // Tier: L0=Wooden Digger (Power 1.0), L1=Basic Pickaxe (Power 1.5), L2=Iron Pickaxe (Power 2.2)
            // Costs: L0->L1=150, L1->L2=400
            runtimeUpgrades.Add(new RuntimeUpgrade
            {
                upgradeId = "tool_tier",
                upgradeName = "Tool Upgrade",
                description = "Upgrade your digging tool for more dig power and deeper reach.",
                category = UpgradeCategory.Tools,
                upgradeType = UpgradeType.ToolTier,
                maxLevel = 2,
                currentLevel = 0,
                // Balance V1: Explicit per-level arrays (values represent dig power for display)
                valuesPerLevel = new float[] { 1.0f, 1.5f, 2.2f },
                creditCostsPerLevel = new int[] { 150, 400 },
                // Legacy fallback
                baseValue = 1.0f,
                valuePerLevel = 0.6f,
                baseCreditCost = 150,
                creditCostMultiplier = 2.5f,
                baseCosts = new List<ResourceRequirement>()
            });

            Debug.Log($"[UpgradeStation] Created {runtimeUpgrades.Count} default runtime upgrades (Balance V1)");
        }

        private void Update()
        {
            if (isOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                CloseStation();
            }
        }

        public string GetInteractionText()
        {
            return $"Press E to use {stationName}";
        }

        public void Interact(GameObject interactor)
        {
            if (isOpen)
            {
                CloseStation();
            }
            else
            {
                OpenStation();
            }
        }

        public void OnHoverEnter()
        {
            if (highlightEffect != null)
            {
                highlightEffect.SetActive(true);
            }
        }

        public void OnHoverExit()
        {
            if (highlightEffect != null)
            {
                highlightEffect.SetActive(false);
            }
        }

        public void OpenStation()
        {
            isOpen = true;
            CurrentStation = this;

            // Tell interaction system that UI is open
            if (Interaction.InteractionSystem.Instance != null)
            {
                Interaction.InteractionSystem.Instance.SetUIOpen(true);
            }

            if (openSound != null && audioSource != null)
            {
                audioSource.PlayOneShot(openSound);
            }

            UpgradeStationUI.Instance?.ShowUI(this);

            if (Player.FirstPersonController.Instance != null)
            {
                Player.FirstPersonController.Instance.CanMove = false;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            SetPanelLights(activeColor);

            OnStationOpened?.Invoke();
            Debug.Log($"[UpgradeStation] Opened {stationName}");
        }

        public void CloseStation()
        {
            isOpen = false;
            CurrentStation = null;

            UpgradeStationUI.Instance?.HideUI();

            // Tell interaction system that UI is closed
            if (Interaction.InteractionSystem.Instance != null)
            {
                Interaction.InteractionSystem.Instance.SetUIOpen(false);
            }

            if (Player.FirstPersonController.Instance != null)
            {
                Player.FirstPersonController.Instance.CanMove = true;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            SetPanelLights(idleColor);

            OnStationClosed?.Invoke();
            Debug.Log($"[UpgradeStation] Closed {stationName}");
        }

        public bool CanPurchaseUpgrade(UpgradeNode upgrade)
        {
            if (upgrade == null || upgrade.IsMaxLevel) return false;

            // Check prerequisites
            foreach (var prereqId in upgrade.requiredUpgradeIds)
            {
                if (!IsUpgradeUnlocked(prereqId))
                {
                    return false;
                }
            }

            // Check cost
            var inventory = Inventory.InventorySystem.Instance;
            if (inventory == null) return false;

            var costs = upgrade.GetCostForNextLevel();
            foreach (var cost in costs)
            {
                if (inventory.GetResourceCount(cost.resourceType) < cost.amount)
                {
                    return false;
                }
            }

            return true;
        }

        public bool PurchaseUpgrade(UpgradeNode upgrade)
        {
            if (!CanPurchaseUpgrade(upgrade))
            {
                if (errorSound != null && audioSource != null)
                {
                    audioSource.PlayOneShot(errorSound);
                }
                OnUpgradeFailed?.Invoke(upgrade);
                return false;
            }

            // Consume resources
            var inventory = Inventory.InventorySystem.Instance;
            var costs = upgrade.GetCostForNextLevel();

            foreach (var cost in costs)
            {
                inventory.RemoveResource(cost.resourceType, cost.amount);
            }

            // Apply upgrade
            upgrade.currentLevel++;
            upgradeLevels[upgrade.upgradeId] = upgrade.currentLevel;

            // Apply effect
            ApplyUpgradeEffect(upgrade);

            // Play effects
            if (upgradeSound != null && audioSource != null)
            {
                audioSource.PlayOneShot(upgradeSound);
            }

            if (upgradeParticles != null)
            {
                upgradeParticles.Play();
            }

            SaveUpgradeProgress();

            OnUpgradeApplied?.Invoke(upgrade);
            Debug.Log($"[UpgradeStation] Applied upgrade: {upgrade.upgradeName} Level {upgrade.currentLevel}");

            return true;
        }

        private void ApplyUpgradeEffect(UpgradeNode upgrade)
        {
            float value = upgrade.GetCurrentValue();

            switch (upgrade.upgradeType)
            {
                case UpgradeType.DigSpeed:
                    ApplyDigSpeedUpgrade(value);
                    break;

                case UpgradeType.DigPower:
                    ApplyDigPowerUpgrade(value);
                    break;

                case UpgradeType.InventorySize:
                    ApplyInventorySizeUpgrade(Mathf.RoundToInt(value));
                    break;

                case UpgradeType.LightRadius:
                    ApplyLightRadiusUpgrade(value);
                    break;

                case UpgradeType.RefinerySpeed:
                    ApplyRefinerySpeedUpgrade(value);
                    break;

                case UpgradeType.RefineryEfficiency:
                    ApplyRefineryEfficiencyUpgrade(value);
                    break;

                case UpgradeType.WorkbenchSpeed:
                    ApplyWorkbenchSpeedUpgrade(value);
                    break;

                case UpgradeType.EnergyCapacity:
                    ApplyEnergyCapacityUpgrade(value);
                    break;

                case UpgradeType.EnergyGeneration:
                    ApplyEnergyGenerationUpgrade(value);
                    break;

                default:
                    Debug.Log($"[UpgradeStation] Upgrade type {upgrade.upgradeType} not yet implemented");
                    break;
            }
        }

        #region Upgrade Applications

        /// <summary>
        /// Ensures the player light reference is cached. Uses PlayerHeadlamp first, then fallback search.
        /// </summary>
        private void EnsurePlayerLight()
        {
            // If already found and valid, return
            if (cachedPlayerLight != null) return;

            // Try PlayerHeadlamp first (preferred)
            if (Player.PlayerHeadlamp.Instance != null && Player.PlayerHeadlamp.Instance.HeadlampLight != null)
            {
                cachedPlayerLight = Player.PlayerHeadlamp.Instance.HeadlampLight;
                Debug.Log($"[UpgradeStation] Player light found via PlayerHeadlamp: {cachedPlayerLight.name}");
                return;
            }

            // Fallback: search in FirstPersonController children
            if (Player.FirstPersonController.Instance != null)
            {
                cachedPlayerLight = Player.FirstPersonController.Instance.GetComponentInChildren<Light>(includeInactive: true);
                if (cachedPlayerLight != null)
                {
                    Debug.Log($"[UpgradeStation] Player light found in FirstPersonController children: {cachedPlayerLight.name}");
                    return;
                }
            }

            // Still null - log warning only once
            if (!playerLightSearched)
            {
                playerLightSearched = true;
                Debug.LogWarning("[UpgradeStation] Player light not found. Ensure PlayerHeadlamp component is on the player.");
            }
        }

        /// <summary>
        /// Gets the player light, ensuring it's cached first.
        /// </summary>
        private Light GetPlayerLight()
        {
            EnsurePlayerLight();
            return cachedPlayerLight;
        }

        private void ApplyDigSpeedUpgrade(float multiplier)
        {
            // Apply to DiggingSystemV2
            if (DiggingSystemV2.Instance != null)
            {
                DiggingSystemV2.Instance.SetDigSpeedMultiplier(multiplier);
                Debug.Log($"[UpgradeStation] Dig speed set to {multiplier}x");
            }
            else
            {
                Debug.LogWarning($"[UpgradeStation] DiggingSystemV2.Instance is null - cannot apply dig speed {multiplier}x");
            }
        }

        private void ApplyDigPowerUpgrade(float value)
        {
            Debug.Log($"[UpgradeStation] Dig power set to {value}");
        }

        private void ApplyInventorySizeUpgrade(int newSize)
        {
            // Would need to modify InventorySystem to allow dynamic size changes
            Debug.Log($"[UpgradeStation] Inventory size upgraded to {newSize}");
        }

        private void ApplyLightRadiusUpgrade(float radius)
        {
            var playerLight = GetPlayerLight();
            if (playerLight != null)
            {
                float oldRadius = playerLight.range;
                playerLight.range = radius;
                Debug.Log($"[UpgradeStation] Light radius set to {radius:F1}m (was {oldRadius:F1}m)");
            }
            else
            {
                Debug.LogWarning($"[UpgradeStation] Cannot apply Light Radius {radius:F1}m: Player light not ready");
            }
        }

        private void ApplyRefinerySpeedUpgrade(float multiplier)
        {
            var refinery = FindObjectOfType<Refinery>();
            if (refinery != null)
            {
                refinery.SetSpeedMultiplier(multiplier);
                Debug.Log($"[UpgradeStation] Refinery speed set to {multiplier}x");
            }
        }

        private void ApplyRefineryEfficiencyUpgrade(float multiplier)
        {
            var refinery = FindObjectOfType<Refinery>();
            if (refinery != null)
            {
                refinery.SetEfficiencyMultiplier(multiplier);
                Debug.Log($"[UpgradeStation] Refinery efficiency set to {multiplier}x");
            }
        }

        private void ApplyWorkbenchSpeedUpgrade(float multiplier)
        {
            // NOTE: Workbench system removed - UpgradeStation is now the single upgrade point
            // This upgrade type is deprecated but kept for save compatibility
            Debug.Log($"[UpgradeStation] Workbench speed upgrade not available - Workbench system removed");
        }

        private void ApplyEnergyCapacityUpgrade(float capacity)
        {
            var energyManager = Energy.EnergyManager.Instance;
            if (energyManager != null)
            {
                energyManager.SetMaxEnergy(capacity);
                Debug.Log($"[UpgradeStation] Energy capacity set to {capacity}");
            }
        }

        private void ApplyEnergyGenerationUpgrade(float rate)
        {
            Debug.Log($"[UpgradeStation] Energy generation rate set to {rate}");
        }

        #endregion

        public bool IsUpgradeUnlocked(string upgradeId)
        {
            return upgradeLevels.ContainsKey(upgradeId) && upgradeLevels[upgradeId] > 0;
        }

        public int GetUpgradeLevel(string upgradeId)
        {
            return upgradeLevels.ContainsKey(upgradeId) ? upgradeLevels[upgradeId] : 0;
        }

        public List<UpgradeNode> GetUpgradesForCategory(UpgradeCategory category)
        {
            List<UpgradeNode> result = new List<UpgradeNode>();

            foreach (var tree in availableTrees)
            {
                if (tree.category == category)
                {
                    result.AddRange(tree.upgrades);
                }
            }

            return result;
        }

        private void SetPanelLights(Color color)
        {
            if (panelLights != null)
            {
                foreach (var light in panelLights)
                {
                    if (light != null)
                    {
                        light.color = color;
                    }
                }
            }
        }

        private void SaveUpgradeProgress()
        {
            // Save to PlayerPrefs (simple persistence)
            foreach (var kvp in upgradeLevels)
            {
                PlayerPrefs.SetInt($"Upgrade_{kvp.Key}", kvp.Value);
            }
            PlayerPrefs.Save();
        }

        private void LoadUpgradeProgress()
        {
            upgradeLevels.Clear();

            foreach (var tree in availableTrees)
            {
                foreach (var upgrade in tree.upgrades)
                {
                    string key = $"Upgrade_{upgrade.upgradeId}";
                    if (PlayerPrefs.HasKey(key))
                    {
                        int level = PlayerPrefs.GetInt(key);
                        upgrade.currentLevel = level;
                        upgradeLevels[upgrade.upgradeId] = level;
                    }
                }
            }
        }

        public void ResetAllUpgrades()
        {
            foreach (var tree in availableTrees)
            {
                foreach (var upgrade in tree.upgrades)
                {
                    upgrade.currentLevel = 0;
                    PlayerPrefs.DeleteKey($"Upgrade_{upgrade.upgradeId}");
                }
            }

            foreach (var upgrade in runtimeUpgrades)
            {
                upgrade.currentLevel = 0;
                PlayerPrefs.DeleteKey($"RuntimeUpgrade_{upgrade.upgradeId}");
            }

            upgradeLevels.Clear();
            PlayerPrefs.Save();

            Debug.Log("[UpgradeStation] All upgrades reset");
        }

        #region Runtime Upgrade Methods

        /// <summary>
        /// Checks if the player can afford a runtime upgrade.
        /// V1: Requires Credits (money) as primary cost.
        /// Resource costs are checked as secondary/optional requirements.
        /// </summary>
        public bool CanPurchaseRuntimeUpgrade(RuntimeUpgrade upgrade)
        {
            if (upgrade == null || upgrade.IsMaxLevel) return false;

            // === PRIMARY CHECK: Credits (Money) ===
            int creditCost = upgrade.GetNextLevelCreditCost();
            if (creditCost > 0)
            {
                if (CurrencyManager.Instance == null)
                {
                    Debug.LogWarning("[UpgradeStation] CurrencyManager.Instance is null - cannot check credit cost.");
                    return false;
                }

                if (!CurrencyManager.Instance.CanAfford(creditCost))
                {
                    return false;
                }
            }

            // === SECONDARY CHECK: Resources (Optional) ===
            // If baseCosts is empty, skip resource check (credits-only mode)
            var resourceCosts = upgrade.GetCostForNextLevel();
            if (resourceCosts.Count > 0)
            {
                var inventory = Inventory.InventorySystem.Instance;
                if (inventory == null) return false;

                foreach (var cost in resourceCosts)
                {
                    if (inventory.GetResourceCount(cost.resourceType) < cost.amount)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Purchases a runtime upgrade.
        /// V1: Spends Credits (money) first, then consumes optional resources.
        /// </summary>
        public bool PurchaseRuntimeUpgrade(RuntimeUpgrade upgrade)
        {
            Debug.Log($"[UpgradeStation] Attempting to purchase upgrade: {upgrade.upgradeName}");

            if (!CanPurchaseRuntimeUpgrade(upgrade))
            {
                Debug.Log($"[UpgradeStation] Cannot afford upgrade: {upgrade.upgradeName}");
                if (errorSound != null && audioSource != null)
                {
                    audioSource.PlayOneShot(errorSound);
                }
                return false;
            }

            // === STEP 1: Spend Credits (Primary Cost) ===
            int creditCost = upgrade.GetNextLevelCreditCost();
            if (creditCost > 0)
            {
                if (CurrencyManager.Instance == null)
                {
                    Debug.LogError("[UpgradeStation] CurrencyManager.Instance is null - cannot spend credits!");
                    return false;
                }

                bool spent = CurrencyManager.Instance.Spend(creditCost);
                if (!spent)
                {
                    Debug.LogWarning($"[UpgradeStation] Failed to spend {creditCost} credits for upgrade: {upgrade.upgradeName}");
                    if (errorSound != null && audioSource != null)
                    {
                        audioSource.PlayOneShot(errorSound);
                    }
                    return false;
                }
                Debug.Log($"[UpgradeStation] Spent {creditCost} credits for {upgrade.upgradeName}");
            }

            // === STEP 2: Consume Resources (Optional/Secondary Cost) ===
            var resourceCosts = upgrade.GetCostForNextLevel();
            if (resourceCosts.Count > 0)
            {
                var inventory = Inventory.InventorySystem.Instance;
                if (inventory != null)
                {
                    foreach (var cost in resourceCosts)
                    {
                        inventory.RemoveResource(cost.resourceType, cost.amount);
                        Debug.Log($"[UpgradeStation] Consumed {cost.amount}x {cost.resourceType}");
                    }
                }
            }

            // === STEP 3: Apply upgrade ===
            upgrade.currentLevel++;
            upgradeLevels[upgrade.upgradeId] = upgrade.currentLevel;

            // Apply effect
            ApplyRuntimeUpgradeEffect(upgrade);

            // Play effects
            if (upgradeSound != null && audioSource != null)
            {
                audioSource.PlayOneShot(upgradeSound);
            }

            if (upgradeParticles != null)
            {
                upgradeParticles.Play();
            }

            SaveRuntimeUpgradeProgress();

            Debug.Log($"[UpgradeStation] Upgraded {upgrade.upgradeName} to level {upgrade.currentLevel}");
            return true;
        }

        private void ApplyRuntimeUpgradeEffect(RuntimeUpgrade upgrade)
        {
            float newValue = upgrade.GetCurrentValue();
            float oldValue = upgrade.currentLevel > 0 ? upgrade.GetValueAtLevel(upgrade.currentLevel - 1) : newValue;

            switch (upgrade.upgradeType)
            {
                case UpgradeType.DigSpeed:
                    // Apply to DiggingSystemV2
                    if (DiggingSystemV2.Instance != null)
                    {
                        DiggingSystemV2.Instance.SetDigSpeedMultiplier(newValue);
                        Debug.Log($"[UpgradeStation] Dig Speed upgraded: {oldValue:F2}x -> {newValue:F2}x (level {upgrade.currentLevel})");
                    }
                    else
                    {
                        Debug.LogWarning($"[UpgradeStation] DiggingSystemV2.Instance is null - cannot apply dig speed {newValue}x");
                    }
                    break;

                case UpgradeType.InventorySize:
                    var inventory = Inventory.InventorySystem.Instance;
                    if (inventory != null)
                    {
                        int oldSlots = inventory.MaxSlots;
                        int newSlots = Mathf.RoundToInt(newValue);
                        inventory.SetMaxSlots(newSlots);
                        Debug.Log($"[UpgradeStation] Inventory Size upgraded: {oldSlots} -> {newSlots} slots (level {upgrade.currentLevel})");
                    }
                    else
                    {
                        Debug.LogWarning("[UpgradeStation] InventorySystem.Instance is null - cannot apply inventory size upgrade");
                    }
                    break;

                case UpgradeType.LightRadius:
                    var playerLightRef = GetPlayerLight();
                    if (playerLightRef != null)
                    {
                        float oldRadius = playerLightRef.range;
                        playerLightRef.range = newValue;
                        Debug.Log($"[UpgradeStation] Light Radius upgraded: {oldRadius:F1}m -> {newValue:F1}m (level {upgrade.currentLevel})");
                    }
                    else
                    {
                        Debug.LogWarning("[UpgradeStation] Cannot apply Light Radius: Player light not ready");
                    }
                    break;

                case UpgradeType.MoveSpeed:
                    var player = Player.FirstPersonController.Instance;
                    if (player != null)
                    {
                        player.SetMoveSpeed(newValue);
                        Debug.Log($"[UpgradeStation] Move Speed upgraded: {oldValue:F1} -> {newValue:F1} (level {upgrade.currentLevel})");
                    }
                    else
                    {
                        Debug.LogWarning("[UpgradeStation] FirstPersonController.Instance is null - cannot apply move speed upgrade");
                    }
                    break;

                case UpgradeType.EnergyCapacity:
                    var energyManager = Energy.EnergyManager.Instance;
                    if (energyManager != null)
                    {
                        energyManager.SetMaxEnergy(newValue);
                        Debug.Log($"[UpgradeStation] Energy Capacity upgraded: {oldValue:F0} -> {newValue:F0} (level {upgrade.currentLevel})");
                    }
                    else
                    {
                        Debug.LogWarning("[UpgradeStation] EnergyManager.Instance is null - cannot apply energy capacity upgrade");
                    }
                    break;

                case UpgradeType.ToolTier:
                    ApplyToolTierUpgrade(upgrade);
                    break;

                default:
                    Debug.Log($"[UpgradeStation] Upgrade type {upgrade.upgradeType} applied with value: {newValue}");
                    break;
            }
        }

        /// <summary>
        /// Applies the tool tier upgrade to DiggingSystemV2.
        /// </summary>
        private void ApplyToolTierUpgrade(RuntimeUpgrade upgrade)
        {
            if (DiggingSystemV2.Instance == null)
            {
                Debug.LogWarning("[UpgradeStation] DiggingSystemV2.Instance is null - cannot apply tool tier upgrade");
                return;
            }

            // Map upgrade level to tool tier
            ToolTier tier;
            string oldToolName = DiggingSystemV2.Instance.CurrentToolName;
            float oldDigPower = DiggingSystemV2.Instance.CurrentDigPower;

            switch (upgrade.currentLevel)
            {
                case 0:
                    tier = ToolTier.WoodenDigger;
                    break;
                case 1:
                    tier = ToolTier.BasicPickaxe;
                    break;
                case 2:
                    tier = ToolTier.IronPickaxe;
                    break;
                default:
                    tier = ToolTier.IronPickaxe; // Max tier
                    break;
            }

            DiggingSystemV2.Instance.SetToolTier(tier);

            string newToolName = DiggingSystemV2.Instance.CurrentToolName;
            float newDigPower = DiggingSystemV2.Instance.CurrentDigPower;

            Debug.Log($"[UpgradeStation] Tool Tier upgraded: {oldToolName} (Power {oldDigPower:F2}) -> {newToolName} (Power {newDigPower:F2})");
        }

        private void SaveRuntimeUpgradeProgress()
        {
            foreach (var upgrade in runtimeUpgrades)
            {
                PlayerPrefs.SetInt($"RuntimeUpgrade_{upgrade.upgradeId}", upgrade.currentLevel);
            }
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Loads saved upgrade levels from PlayerPrefs. Does NOT apply effects.
        /// Effects are applied separately in ApplyAllLoadedUpgradeEffects().
        /// </summary>
        private void LoadRuntimeUpgradeLevels()
        {
            Debug.Log("[UpgradeStation] Loading saved runtime upgrade levels...");

            foreach (var upgrade in runtimeUpgrades)
            {
                string key = $"RuntimeUpgrade_{upgrade.upgradeId}";
                if (PlayerPrefs.HasKey(key))
                {
                    int savedLevel = PlayerPrefs.GetInt(key);
                    // Clamp to valid range
                    savedLevel = Mathf.Clamp(savedLevel, 0, upgrade.maxLevel);
                    upgrade.currentLevel = savedLevel;
                    upgradeLevels[upgrade.upgradeId] = upgrade.currentLevel;

                    Debug.Log($"[UpgradeStation] Loaded {upgrade.upgradeName}: Level {upgrade.currentLevel}/{upgrade.maxLevel}");
                }
                else
                {
                    Debug.Log($"[UpgradeStation] No saved data for {upgrade.upgradeName}, starting at Level 0/{upgrade.maxLevel}");
                }
            }
        }

        /// <summary>
        /// Tracks which upgrades have had their effects successfully applied.
        /// </summary>
        private HashSet<string> appliedUpgradeEffects = new HashSet<string>();

        /// <summary>
        /// Applies effects for all loaded upgrade levels. Called in Start() after other systems initialize.
        /// Only applies each upgrade once, and logs if systems are unavailable.
        /// </summary>
        private void ApplyAllLoadedUpgradeEffects()
        {
            Debug.Log("[UpgradeStation] Applying loaded upgrade effects...");

            int applied = 0;
            int skipped = 0;

            foreach (var upgrade in runtimeUpgrades)
            {
                // Skip if already successfully applied
                if (appliedUpgradeEffects.Contains(upgrade.upgradeId))
                {
                    skipped++;
                    continue;
                }

                bool success = TryApplyUpgradeEffect(upgrade);
                if (success)
                {
                    appliedUpgradeEffects.Add(upgrade.upgradeId);
                    applied++;
                }
            }

            Debug.Log($"[UpgradeStation] Applied {applied} upgrade effects, {skipped} already applied, {runtimeUpgrades.Count - applied - skipped} pending");
        }

        /// <summary>
        /// Attempts to apply an upgrade effect. Returns true if successful.
        /// </summary>
        private bool TryApplyUpgradeEffect(RuntimeUpgrade upgrade)
        {
            float value = upgrade.GetCurrentValue();

            switch (upgrade.upgradeType)
            {
                case UpgradeType.DigSpeed:
                    if (DiggingSystemV2.Instance == null)
                    {
                        Debug.LogWarning($"[UpgradeStation] Cannot apply {upgrade.upgradeName}: DiggingSystemV2 not ready");
                        return false;
                    }
                    DiggingSystemV2.Instance.SetDigSpeedMultiplier(value);
                    Debug.Log($"[UpgradeStation] Applied {upgrade.upgradeName} Lv{upgrade.currentLevel}: multiplier = {value:F2}x");
                    return true;

                case UpgradeType.InventorySize:
                    if (Inventory.InventorySystem.Instance == null)
                    {
                        Debug.LogWarning($"[UpgradeStation] Cannot apply {upgrade.upgradeName}: InventorySystem not ready");
                        return false;
                    }
                    int slots = Mathf.RoundToInt(value);
                    Inventory.InventorySystem.Instance.SetMaxSlots(slots);
                    Debug.Log($"[UpgradeStation] Applied {upgrade.upgradeName} Lv{upgrade.currentLevel}: maxSlots = {slots}");
                    return true;

                case UpgradeType.LightRadius:
                    var playerLightTry = GetPlayerLight();
                    if (playerLightTry == null)
                    {
                        // Don't log warning on every retry - EnsurePlayerLight logs once
                        return false;
                    }
                    playerLightTry.range = value;
                    Debug.Log($"[UpgradeStation] Applied {upgrade.upgradeName} Lv{upgrade.currentLevel}: range = {value:F1}m");
                    return true;

                case UpgradeType.MoveSpeed:
                    if (Player.FirstPersonController.Instance == null)
                    {
                        Debug.LogWarning($"[UpgradeStation] Cannot apply {upgrade.upgradeName}: Player not ready");
                        return false;
                    }
                    Player.FirstPersonController.Instance.SetMoveSpeed(value);
                    Debug.Log($"[UpgradeStation] Applied {upgrade.upgradeName} Lv{upgrade.currentLevel}: speed = {value:F1}");
                    return true;

                case UpgradeType.EnergyCapacity:
                    if (Energy.EnergyManager.Instance == null)
                    {
                        Debug.LogWarning($"[UpgradeStation] Cannot apply {upgrade.upgradeName}: EnergyManager not ready");
                        return false;
                    }
                    Energy.EnergyManager.Instance.SetMaxEnergy(value);
                    Debug.Log($"[UpgradeStation] Applied {upgrade.upgradeName} Lv{upgrade.currentLevel}: maxEnergy = {value:F0}");
                    return true;

                case UpgradeType.ToolTier:
                    if (DiggingSystemV2.Instance == null)
                    {
                        Debug.LogWarning($"[UpgradeStation] Cannot apply {upgrade.upgradeName}: DiggingSystemV2 not ready");
                        return false;
                    }
                    ToolTier tier = (ToolTier)Mathf.Clamp(upgrade.currentLevel, 0, 2);
                    DiggingSystemV2.Instance.SetToolTier(tier);
                    Debug.Log($"[UpgradeStation] Applied {upgrade.upgradeName} Lv{upgrade.currentLevel}: tier = {tier}");
                    return true;

                default:
                    Debug.Log($"[UpgradeStation] Applied {upgrade.upgradeName} Lv{upgrade.currentLevel}: value = {value:F2}");
                    return true;
            }
        }

        /// <summary>
        /// Legacy method name for backwards compatibility.
        /// </summary>
        private void LoadRuntimeUpgradeProgress()
        {
            LoadRuntimeUpgradeLevels();
            ApplyAllLoadedUpgradeEffects();
        }

        /// <summary>
        /// Gets formatted cost text for display in UI.
        /// V1: Shows Credit cost first (primary), then resource costs (secondary).
        /// </summary>
        public string GetUpgradeCostText(RuntimeUpgrade upgrade)
        {
            if (upgrade == null) return "";

            System.Text.StringBuilder sb = new System.Text.StringBuilder();

            // === PRIMARY: Credit cost ===
            int creditCost = upgrade.GetNextLevelCreditCost();
            if (creditCost > 0)
            {
                int playerCredits = CurrencyManager.Instance?.CurrentAmount ?? 0;
                bool canAffordCredits = playerCredits >= creditCost;
                string creditColor = canAffordCredits ? "green" : "red";
                string currencyName = CurrencyManager.Instance?.CurrencyName ?? "Credits";
                sb.AppendLine($"<color={creditColor}>{currencyName}: {playerCredits}/{creditCost}</color>");
            }

            // === SECONDARY: Resource costs ===
            var resourceCosts = upgrade.GetCostForNextLevel();
            if (resourceCosts.Count > 0)
            {
                var inventory = Inventory.InventorySystem.Instance;
                foreach (var cost in resourceCosts)
                {
                    int have = inventory?.GetResourceCount(cost.resourceType) ?? 0;
                    string color = have >= cost.amount ? "green" : "red";
                    sb.AppendLine($"<color={color}>{cost.resourceType}: {have}/{cost.amount}</color>");
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Gets the current level of a runtime upgrade by upgrade type.
        /// </summary>
        public int GetRuntimeUpgradeLevel(UpgradeType type)
        {
            foreach (var upgrade in runtimeUpgrades)
            {
                if (upgrade.upgradeType == type)
                {
                    return upgrade.currentLevel;
                }
            }
            return 0;
        }

        /// <summary>
        /// Gets the tool name for a given tool tier level.
        /// </summary>
        public static string GetToolNameForLevel(int level)
        {
            switch (level)
            {
                case 0: return "Wooden Digger";
                case 1: return "Basic Pickaxe";
                case 2: return "Iron Pickaxe";
                default: return "Unknown Tool";
            }
        }

        /// <summary>
        /// Gets the dig power for a given tool tier level.
        /// </summary>
        public static float GetToolPowerForLevel(int level)
        {
            switch (level)
            {
                case 0: return 1.0f;
                case 1: return 1.5f;
                case 2: return 2.2f;
                default: return 1.0f;
            }
        }

        /// <summary>
        /// Gets the max dig depth for a given tool tier level.
        /// </summary>
        public static float GetToolMaxDepthForLevel(int level)
        {
            switch (level)
            {
                case 0: return 10f;
                case 1: return 25f;
                case 2: return 40f;
                default: return 10f;
            }
        }

        #endregion

        #region DEV Tools

        /// <summary>
        /// Called in Awake when forceResetUpgradesOnStart is true.
        /// Sets all upgrades to level 0 and prepares base-level effects to be applied in Start.
        /// Does NOT load from PlayerPrefs.
        /// </summary>
        private void DevForceResetAllUpgradesToLevelZero()
        {
            Debug.Log("[UpgradeStation] =========================================");
            Debug.Log("[UpgradeStation] DEV MODE: forceResetUpgradesOnStart = TRUE");
            Debug.Log("[UpgradeStation] All upgrades will start at Level 0.");
            Debug.Log("[UpgradeStation] Saved PlayerPrefs data is being IGNORED.");
            Debug.Log("[UpgradeStation] =========================================");

            // Clear any applied effects tracking
            appliedUpgradeEffects.Clear();
            upgradeLevels.Clear();

            // Reset all runtime upgrades to level 0
            foreach (var upgrade in runtimeUpgrades)
            {
                upgrade.currentLevel = 0;
                upgradeLevels[upgrade.upgradeId] = 0;
            }

            // Reset tree-based upgrades too (if any)
            foreach (var tree in availableTrees)
            {
                foreach (var upgrade in tree.upgrades)
                {
                    upgrade.currentLevel = 0;
                    upgradeLevels[upgrade.upgradeId] = 0;
                }
            }

            Debug.Log("[UpgradeStation] DEV: All upgrades reset to Level 0 (ignoring saved data).");
        }

        /// <summary>
        /// Called in Start when forceResetUpgradesOnStart is true.
        /// Applies base-level effects for all upgrades (level 0 state).
        /// </summary>
        private void ApplyBaseLevelEffectsForAllUpgrades()
        {
            Debug.Log("[UpgradeStation] DEV: Applying base-level effects for all upgrades...");

            // Inventory: Level 0 = 20 slots
            if (Inventory.InventorySystem.Instance != null)
            {
                Inventory.InventorySystem.Instance.SetMaxSlots(20);
                Debug.Log("[UpgradeStation] DEV: Set inventory to 20 slots (Level 0)");
            }

            // Dig Speed: Level 0 = 1.0x multiplier
            if (DiggingSystemV2.Instance != null)
            {
                DiggingSystemV2.Instance.SetDigSpeedMultiplier(1f);
                Debug.Log("[UpgradeStation] DEV: Set dig speed to 1.0x (Level 0)");
            }

            // Tool Tier: Level 0 = Wooden Digger
            if (DiggingSystemV2.Instance != null)
            {
                DiggingSystemV2.Instance.SetToolTier(ToolTier.WoodenDigger);
                Debug.Log("[UpgradeStation] DEV: Set tool to Wooden Digger (Level 0)");
            }

            // Light Radius: Level 0 = 8m
            var playerLightBase = GetPlayerLight();
            if (playerLightBase != null)
            {
                playerLightBase.range = 8f;
                Debug.Log("[UpgradeStation] DEV: Set light radius to 8m (Level 0)");
            }
            else
            {
                Debug.Log("[UpgradeStation] DEV: Light radius will be set when player light is available");
            }

            // Move Speed: Level 0 = 5
            if (Player.FirstPersonController.Instance != null)
            {
                Player.FirstPersonController.Instance.SetMoveSpeed(5f);
                Debug.Log("[UpgradeStation] DEV: Set move speed to 5.0 (Level 0)");
            }

            // Energy Capacity: Level 0 = 100
            if (Energy.EnergyManager.Instance != null)
            {
                Energy.EnergyManager.Instance.SetMaxEnergy(100f);
                Debug.Log("[UpgradeStation] DEV: Set energy capacity to 100 (Level 0)");
            }

            // Mark all as applied so we don't double-apply
            foreach (var upgrade in runtimeUpgrades)
            {
                appliedUpgradeEffects.Add(upgrade.upgradeId);
            }

            Debug.Log("[UpgradeStation] DEV: Base-level effects applied for all upgrades.");
        }

        /// <summary>
        /// Logs the current state of all runtime upgrades with their levels.
        /// </summary>
        private void LogAllRuntimeUpgradeStates(string context)
        {
            if (runtimeUpgrades == null || runtimeUpgrades.Count == 0)
            {
                Debug.Log($"{context}: No runtime upgrades configured.");
                return;
            }

            Debug.Log($"{context}: Runtime upgrade states ({runtimeUpgrades.Count} upgrades):");

            foreach (var upgrade in runtimeUpgrades)
            {
                string upgradeId = upgrade.upgradeId;
                UpgradeType type = upgrade.upgradeType;
                int level = upgrade.currentLevel;
                int max = upgrade.maxLevel;
                float value = upgrade.GetCurrentValue();

                // Check if saved in PlayerPrefs
                string savedKey = $"RuntimeUpgrade_{upgradeId}";
                string savedInfo = PlayerPrefs.HasKey(savedKey)
                    ? $"saved={PlayerPrefs.GetInt(savedKey)}"
                    : "no save";

                Debug.Log($"  [{upgrade.upgradeName}] ({type}): Level {level}/{max}, Value={value:F2}, {savedInfo}");
            }
        }

        /// <summary>
        /// DEV ONLY: Resets all runtime upgrades to level 0 and clears saved data.
        /// Use this to test the upgrade flow from scratch.
        /// </summary>
        [ContextMenu("DEV: Reset All Upgrades")]
        public void DevResetAllUpgrades()
        {
            Debug.Log("[UpgradeStation] DEV RESET: Resetting all upgrades to level 0...");

            // Clear applied effects tracking
            appliedUpgradeEffects.Clear();

            // Reset all runtime upgrade levels
            foreach (var upgrade in runtimeUpgrades)
            {
                upgrade.currentLevel = 0;
                upgradeLevels[upgrade.upgradeId] = 0;

                // Clear from PlayerPrefs
                string key = $"RuntimeUpgrade_{upgrade.upgradeId}";
                if (PlayerPrefs.HasKey(key))
                {
                    PlayerPrefs.DeleteKey(key);
                }

                Debug.Log($"[UpgradeStation] Reset {upgrade.upgradeName} to Level 0/{upgrade.maxLevel}");
            }

            // Save cleared PlayerPrefs
            PlayerPrefs.Save();

            // Reset systems to base values
            // Inventory
            if (Inventory.InventorySystem.Instance != null)
            {
                Inventory.InventorySystem.Instance.SetMaxSlots(20);
                Debug.Log("[UpgradeStation] Reset inventory to 20 slots");
            }

            // Dig Speed
            if (DiggingSystemV2.Instance != null)
            {
                DiggingSystemV2.Instance.SetDigSpeedMultiplier(1f);
                DiggingSystemV2.Instance.SetToolTier(ToolTier.WoodenDigger);
                Debug.Log("[UpgradeStation] Reset dig speed to 1.0x and tool to Wooden Digger");
            }

            // Light
            var playerLightReset = GetPlayerLight();
            if (playerLightReset != null)
            {
                playerLightReset.range = 8f;
                Debug.Log("[UpgradeStation] Reset light radius to 8m");
            }

            // Move Speed
            if (Player.FirstPersonController.Instance != null)
            {
                Player.FirstPersonController.Instance.SetMoveSpeed(5f);
                Debug.Log("[UpgradeStation] Reset move speed to 5.0");
            }

            // Energy
            if (Energy.EnergyManager.Instance != null)
            {
                Energy.EnergyManager.Instance.SetMaxEnergy(100f);
                Debug.Log("[UpgradeStation] Reset energy capacity to 100");
            }

            Debug.Log("[UpgradeStation] DEV RESET COMPLETE: All upgrades set to level 0 and base stats restored.");
        }

        /// <summary>
        /// DEV ONLY: Clears all saved upgrade data from PlayerPrefs.
        /// </summary>
        [ContextMenu("DEV: Clear Saved Upgrade Data")]
        public void DevClearSavedUpgradeData()
        {
            Debug.Log("[UpgradeStation] DEV: Clearing all saved upgrade data from PlayerPrefs...");

            foreach (var upgrade in runtimeUpgrades)
            {
                string key = $"RuntimeUpgrade_{upgrade.upgradeId}";
                if (PlayerPrefs.HasKey(key))
                {
                    PlayerPrefs.DeleteKey(key);
                    Debug.Log($"[UpgradeStation] Deleted key: {key}");
                }
            }

            PlayerPrefs.Save();
            Debug.Log("[UpgradeStation] DEV: Saved upgrade data cleared. Restart Play Mode to see fresh state.");
        }

        /// <summary>
        /// DEV ONLY: Logs the current state of all upgrades.
        /// </summary>
        [ContextMenu("DEV: Log Upgrade States")]
        public void DevLogUpgradeStates()
        {
            Debug.Log("========== UPGRADE STATES ==========");
            foreach (var upgrade in runtimeUpgrades)
            {
                string savedKey = $"RuntimeUpgrade_{upgrade.upgradeId}";
                int savedValue = PlayerPrefs.HasKey(savedKey) ? PlayerPrefs.GetInt(savedKey) : -1;
                float currentValue = upgrade.GetCurrentValue();

                Debug.Log($"[{upgrade.upgradeName}] " +
                         $"Level: {upgrade.currentLevel}/{upgrade.maxLevel}, " +
                         $"Value: {currentValue:F2}, " +
                         $"SavedInPrefs: {(savedValue >= 0 ? savedValue.ToString() : "none")}");
            }
            Debug.Log("=====================================");
        }

        #endregion
    }

    /// <summary>
    /// Runtime upgrade class for in-memory upgrades.
    /// V1: Uses explicit per-level arrays for values and costs (data-driven balance).
    /// Resource costs are kept as optional secondary requirements.
    /// </summary>
    [System.Serializable]
    public class RuntimeUpgrade
    {
        public string upgradeId;
        public string upgradeName;
        public string description;
        public UpgradeCategory category;
        public UpgradeType upgradeType;
        public int maxLevel = 3;
        public int currentLevel = 0;

        [Header("Per-Level Data (Balance V1)")]
        [Tooltip("Values for each level (index 0 = level 0, index 1 = level 1, etc.)")]
        public float[] valuesPerLevel;

        [Tooltip("Credit costs to upgrade TO each level (index 0 = cost to reach L0 (usually 0), index 1 = cost L0->L1, etc.)")]
        public int[] creditCostsPerLevel;

        [Header("Legacy Fields (for backwards compatibility)")]
        public float baseValue;
        public float valuePerLevel;
        public int baseCreditCost = 100;
        public float creditCostMultiplier = 1.5f;

        [Header("Resource Costs (Optional/Secondary)")]
        [Tooltip("Optional resource costs in addition to credits. Set empty to use credits only.")]
        public List<ResourceRequirement> baseCosts = new List<ResourceRequirement>();
        public float costMultiplier = 1.5f;

        public bool IsMaxLevel => currentLevel >= maxLevel;

        /// <summary>
        /// Gets the value at the current level using per-level array.
        /// Falls back to formula if array not set.
        /// </summary>
        public float GetCurrentValue()
        {
            // Use per-level array if available
            if (valuesPerLevel != null && valuesPerLevel.Length > 0)
            {
                int index = Mathf.Clamp(currentLevel, 0, valuesPerLevel.Length - 1);
                return valuesPerLevel[index];
            }
            // Fallback to legacy formula
            return baseValue + (valuePerLevel * currentLevel);
        }

        /// <summary>
        /// Gets the value at the next level using per-level array.
        /// Falls back to formula if array not set.
        /// </summary>
        public float GetNextValue()
        {
            if (IsMaxLevel) return GetCurrentValue();

            // Use per-level array if available
            if (valuesPerLevel != null && valuesPerLevel.Length > 0)
            {
                int nextIndex = Mathf.Clamp(currentLevel + 1, 0, valuesPerLevel.Length - 1);
                return valuesPerLevel[nextIndex];
            }
            // Fallback to legacy formula
            return baseValue + (valuePerLevel * (currentLevel + 1));
        }

        /// <summary>
        /// Gets the credit cost for upgrading to the next level.
        /// Uses per-level array if available, otherwise falls back to formula.
        /// </summary>
        /// <returns>Credit cost for next level, or 0 if at max level.</returns>
        public int GetNextLevelCreditCost()
        {
            if (IsMaxLevel) return 0;

            // Use per-level costs array if available
            // creditCostsPerLevel[currentLevel] = cost to go from currentLevel to currentLevel+1
            if (creditCostsPerLevel != null && creditCostsPerLevel.Length > currentLevel)
            {
                return creditCostsPerLevel[currentLevel];
            }

            // Fallback to legacy formula
            float multiplier = Mathf.Pow(creditCostMultiplier, currentLevel);
            return Mathf.CeilToInt(baseCreditCost * multiplier);
        }

        /// <summary>
        /// Gets the value at a specific level (for UI preview).
        /// </summary>
        public float GetValueAtLevel(int level)
        {
            if (valuesPerLevel != null && valuesPerLevel.Length > 0)
            {
                int index = Mathf.Clamp(level, 0, valuesPerLevel.Length - 1);
                return valuesPerLevel[index];
            }
            return baseValue + (valuePerLevel * level);
        }

        public List<ResourceRequirement> GetCostForNextLevel()
        {
            List<ResourceRequirement> costs = new List<ResourceRequirement>();

            if (IsMaxLevel) return costs;

            float multiplier = Mathf.Pow(costMultiplier, currentLevel);

            foreach (var baseCost in baseCosts)
            {
                costs.Add(new ResourceRequirement
                {
                    resourceType = baseCost.resourceType,
                    amount = Mathf.CeilToInt(baseCost.amount * multiplier)
                });
            }

            return costs;
        }
    }
}
