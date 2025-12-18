using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;

namespace UnderTheFloor.Energy
{
    public class EnergyManager : MonoBehaviour
    {
        [Header("Energy Settings")]
        [SerializeField] private float maxEnergy = 100f;
        [SerializeField] private float currentEnergy = 100f;
        [SerializeField] private float baseGenerationRate = 0f;

        [Header("Low Energy Warning")]
        [SerializeField] private float lowEnergyThreshold = 20f;

        public static EnergyManager Instance { get; private set; }

        // Events
        public UnityAction<float, float> OnEnergyChanged; // current, max
        public UnityAction OnEnergyDepleted;
        public UnityAction OnEnergyRestored;
        public UnityAction OnLowEnergy;

        // Registered energy sources and consumers
        private List<EnergySource> energySources = new List<EnergySource>();
        private List<EnergyConsumer> energyConsumers = new List<EnergyConsumer>();

        // Properties
        public float CurrentEnergy => currentEnergy;
        public float MaxEnergy => maxEnergy;
        public float EnergyPercent => maxEnergy > 0 ? currentEnergy / maxEnergy : 0f;
        public bool HasPower => currentEnergy > 0;
        public bool IsLowEnergy => currentEnergy <= lowEnergyThreshold;

        private bool wasLowEnergy = false;
        private bool wasDepleted = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;

                // DontDestroyOnLoad only works on root GameObjects
                if (transform.parent != null)
                {
                    transform.SetParent(null);
                }
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Update()
        {
            // Generate energy from all sources
            float totalGeneration = baseGenerationRate;

            foreach (var source in energySources)
            {
                if (source != null && source.IsActive)
                {
                    totalGeneration += source.GetGenerationRate();
                }
            }

            // Add generated energy
            if (totalGeneration > 0)
            {
                AddEnergy(totalGeneration * Time.deltaTime);
            }

            // Check for low energy state changes
            CheckEnergyStates();
        }

        private void CheckEnergyStates()
        {
            // Check low energy
            if (IsLowEnergy && !wasLowEnergy)
            {
                wasLowEnergy = true;
                OnLowEnergy?.Invoke();
                Debug.Log("[EnergyManager] Low energy warning!");
            }
            else if (!IsLowEnergy && wasLowEnergy)
            {
                wasLowEnergy = false;
            }

            // Check depleted
            if (!HasPower && !wasDepleted)
            {
                wasDepleted = true;
                OnEnergyDepleted?.Invoke();
                Debug.Log("[EnergyManager] Energy depleted!");
            }
            else if (HasPower && wasDepleted)
            {
                wasDepleted = false;
                OnEnergyRestored?.Invoke();
                Debug.Log("[EnergyManager] Energy restored!");
            }
        }

        public bool HasEnergy(float amount)
        {
            return currentEnergy >= amount;
        }

        public bool ConsumeEnergy(float amount)
        {
            if (amount <= 0) return true;

            if (currentEnergy >= amount)
            {
                currentEnergy -= amount;
                OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
                return true;
            }

            return false;
        }

        public void AddEnergy(float amount)
        {
            if (amount <= 0) return;

            float previousEnergy = currentEnergy;
            currentEnergy = Mathf.Min(currentEnergy + amount, maxEnergy);

            if (currentEnergy != previousEnergy)
            {
                OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
            }
        }

        public void SetEnergy(float amount)
        {
            currentEnergy = Mathf.Clamp(amount, 0, maxEnergy);
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        }

        public void SetMaxEnergy(float newMax)
        {
            maxEnergy = Mathf.Max(0, newMax);
            currentEnergy = Mathf.Min(currentEnergy, maxEnergy);
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        }

        public void SetBaseGenerationRate(float rate)
        {
            baseGenerationRate = Mathf.Max(0, rate);
        }

        public void RegisterSource(EnergySource source)
        {
            if (source != null && !energySources.Contains(source))
            {
                energySources.Add(source);
                Debug.Log($"[EnergyManager] Registered energy source: {source.SourceName}");
            }
        }

        public void UnregisterSource(EnergySource source)
        {
            if (energySources.Contains(source))
            {
                energySources.Remove(source);
                Debug.Log($"[EnergyManager] Unregistered energy source: {source.SourceName}");
            }
        }

        public void RegisterConsumer(EnergyConsumer consumer)
        {
            if (consumer != null && !energyConsumers.Contains(consumer))
            {
                energyConsumers.Add(consumer);
                Debug.Log($"[EnergyManager] Registered energy consumer: {consumer.ConsumerName}");
            }
        }

        public void UnregisterConsumer(EnergyConsumer consumer)
        {
            if (energyConsumers.Contains(consumer))
            {
                energyConsumers.Remove(consumer);
                Debug.Log($"[EnergyManager] Unregistered energy consumer: {consumer.ConsumerName}");
            }
        }

        public float GetTotalGenerationRate()
        {
            float total = baseGenerationRate;

            foreach (var source in energySources)
            {
                if (source != null && source.IsActive)
                {
                    total += source.GetGenerationRate();
                }
            }

            return total;
        }

        public float GetTotalConsumptionRate()
        {
            float total = 0;

            foreach (var consumer in energyConsumers)
            {
                if (consumer != null && consumer.IsConsuming)
                {
                    total += consumer.GetConsumptionRate();
                }
            }

            return total;
        }

        public float GetNetEnergyRate()
        {
            return GetTotalGenerationRate() - GetTotalConsumptionRate();
        }

        public void RefillToMax()
        {
            currentEnergy = maxEnergy;
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        }

        public void DrainAll()
        {
            currentEnergy = 0;
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        }

        public string GetEnergyStatus()
        {
            return $"Energy: {currentEnergy:F1}/{maxEnergy:F1} ({EnergyPercent * 100:F0}%)\n" +
                   $"Generation: +{GetTotalGenerationRate():F1}/s\n" +
                   $"Consumption: -{GetTotalConsumptionRate():F1}/s\n" +
                   $"Net: {GetNetEnergyRate():F1}/s";
        }
    }
}
