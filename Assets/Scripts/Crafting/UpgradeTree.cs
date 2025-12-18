using UnityEngine;
using System.Collections.Generic;

namespace UnderTheFloor.Crafting
{
    [CreateAssetMenu(fileName = "New Upgrade Tree", menuName = "Under The Floor/Upgrades/Upgrade Tree")]
    public class UpgradeTree : ScriptableObject
    {
        [Header("Tree Info")]
        public string treeId;
        public string treeName;
        public UpgradeCategory category;
        public Sprite icon;

        [Header("Upgrades")]
        public List<UpgradeNode> upgrades = new List<UpgradeNode>();
    }

    [System.Serializable]
    public class UpgradeNode
    {
        [Header("Basic Info")]
        public string upgradeId;
        public string upgradeName;
        [TextArea(2, 4)]
        public string description;
        public Sprite icon;

        [Header("Tier")]
        public int tier = 1;
        public int maxLevel = 3;
        public int currentLevel = 0;

        [Header("Effect")]
        public UpgradeType upgradeType;
        public float baseValue;
        public float valuePerLevel;

        [Header("Cost")]
        public List<ResourceRequirement> baseCost = new List<ResourceRequirement>();
        public float costMultiplierPerLevel = 1.5f;

        [Header("Prerequisites")]
        public List<string> requiredUpgradeIds = new List<string>();

        public bool IsUnlocked => currentLevel > 0;
        public bool IsMaxLevel => currentLevel >= maxLevel;

        public float GetCurrentValue()
        {
            return baseValue + (valuePerLevel * currentLevel);
        }

        public float GetNextValue()
        {
            if (IsMaxLevel) return GetCurrentValue();
            return baseValue + (valuePerLevel * (currentLevel + 1));
        }

        public List<ResourceRequirement> GetCostForNextLevel()
        {
            List<ResourceRequirement> costs = new List<ResourceRequirement>();

            float multiplier = Mathf.Pow(costMultiplierPerLevel, currentLevel);

            foreach (var baseCostItem in baseCost)
            {
                costs.Add(new ResourceRequirement
                {
                    resourceType = baseCostItem.resourceType,
                    amount = Mathf.CeilToInt(baseCostItem.amount * multiplier)
                });
            }

            return costs;
        }
    }

    public enum UpgradeCategory
    {
        Player,
        Tools,
        Machines,
        Energy,
        Exploration
    }

    public enum UpgradeType
    {
        // Player upgrades
        DigSpeed,
        DigPower,
        InventorySize,
        LightRadius,
        MoveSpeed,
        MaxHealth,
        OxygenCapacity,

        // Machine upgrades
        RefinerySpeed,
        RefineryEfficiency,
        WorkbenchSpeed,
        WorkbenchAutoCraft,

        // Energy upgrades
        EnergyCapacity,
        EnergyGeneration,
        EnergyEfficiency,

        // Tool upgrades
        ToolDurability,
        ToolMaxDepth,
        ToolTier
    }
}
