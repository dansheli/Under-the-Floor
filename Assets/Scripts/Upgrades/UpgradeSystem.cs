using UnityEngine;
using System.Collections.Generic;

namespace UnderTheFloor.Upgrades
{
    public class UpgradeSystem : MonoBehaviour
    {
        [Header("Tool Upgrades")]
        [SerializeField] private List<ToolUpgrade> toolUpgrades = new List<ToolUpgrade>();

        [Header("Starting Tool")]
        [SerializeField] private ToolData startingTool;

        private Inventory.InventorySystem inventory;
        private int currentToolTier = 1;

        public static UpgradeSystem Instance { get; private set; }

        public int CurrentToolTier => currentToolTier;
        public ToolUpgrade NextUpgrade => GetNextUpgrade();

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
            inventory = Inventory.InventorySystem.Instance;

            // Equip starting tool
            if (startingTool != null && inventory != null)
            {
                inventory.EquipTool(startingTool);
            }

            InitializeDefaultUpgrades();
        }

        private void InitializeDefaultUpgrades()
        {
            if (toolUpgrades.Count == 0)
            {
                // Define default upgrades if none are set
                toolUpgrades.Add(new ToolUpgrade
                {
                    upgradeName = "Iron Shovel",
                    tier = 2,
                    requiredResources = new Dictionary<ResourceType, int> { { ResourceType.IronOre, 10 } },
                    resultTool = CreateToolData("Iron Shovel", 2, 1.5f, 100, 15)
                });

                toolUpgrades.Add(new ToolUpgrade
                {
                    upgradeName = "Steel Pickaxe",
                    tier = 3,
                    requiredResources = new Dictionary<ResourceType, int>
                    {
                        { ResourceType.IronOre, 20 },
                        { ResourceType.Coal, 5 }
                    },
                    resultTool = CreateToolData("Steel Pickaxe", 3, 2f, 200, 30)
                });

                toolUpgrades.Add(new ToolUpgrade
                {
                    upgradeName = "Reinforced Drill",
                    tier = 4,
                    requiredResources = new Dictionary<ResourceType, int>
                    {
                        { ResourceType.IronOre, 30 },
                        { ResourceType.Copper, 10 }
                    },
                    resultTool = CreateToolData("Reinforced Drill", 4, 3f, 500, 50)
                });

                toolUpgrades.Add(new ToolUpgrade
                {
                    upgradeName = "Ancient Excavator",
                    tier = 5,
                    requiredResources = new Dictionary<ResourceType, int>
                    {
                        { ResourceType.Gold, 10 },
                        { ResourceType.AncientArtifact, 3 }
                    },
                    resultTool = CreateToolData("Ancient Excavator", 5, 5f, 9999, 100)
                });
            }
        }

        private ToolData CreateToolData(string name, int tier, float speed, int durability, int maxDepth)
        {
            return new ToolData
            {
                toolName = name,
                tier = tier,
                digSpeed = speed,
                durability = durability,
                maxDurability = durability,
                maxDepth = maxDepth
            };
        }

        public ToolUpgrade GetNextUpgrade()
        {
            foreach (var upgrade in toolUpgrades)
            {
                if (upgrade.tier == currentToolTier + 1)
                {
                    return upgrade;
                }
            }
            return null;
        }

        public bool CanAffordUpgrade(ToolUpgrade upgrade)
        {
            if (upgrade == null || inventory == null) return false;

            return inventory.HasResources(upgrade.requiredResources);
        }

        public bool TryUpgrade()
        {
            ToolUpgrade nextUpgrade = GetNextUpgrade();

            if (nextUpgrade == null)
            {
                Debug.Log("No more upgrades available!");
                return false;
            }

            if (!CanAffordUpgrade(nextUpgrade))
            {
                Debug.Log("Not enough resources for upgrade!");
                return false;
            }

            // Consume resources
            foreach (var resource in nextUpgrade.requiredResources)
            {
                inventory.RemoveResource(resource.Key, resource.Value);
            }

            // Apply upgrade
            currentToolTier = nextUpgrade.tier;
            inventory.EquipTool(nextUpgrade.resultTool);

            GameEvents.OnToolUpgraded?.Invoke(nextUpgrade.resultTool);

            Debug.Log($"Upgraded to: {nextUpgrade.upgradeName}");
            return true;
        }

        public List<ToolUpgrade> GetAllUpgrades()
        {
            return toolUpgrades;
        }

        public bool IsUpgradeAvailable(int tier)
        {
            return tier == currentToolTier + 1;
        }
    }

    [System.Serializable]
    public class ToolUpgrade
    {
        public string upgradeName;
        public int tier;
        public Dictionary<ResourceType, int> requiredResources = new Dictionary<ResourceType, int>();
        public ToolData resultTool;
        [TextArea]
        public string description;
    }
}
