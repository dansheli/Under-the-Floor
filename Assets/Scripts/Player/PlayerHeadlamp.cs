using UnityEngine;

namespace UnderTheFloor.Player
{
    /// <summary>
    /// Manages the player's headlamp/flashlight for underground exploration.
    /// Creates and configures a Light component as a child of the camera.
    /// Can be toggled on/off with a key (default: L).
    /// </summary>
    public class PlayerHeadlamp : MonoBehaviour
    {
        [Header("Light Settings")]
        [SerializeField] private LightType lightType = LightType.Spot;
        [SerializeField] private float baseRange = 8f;
        [SerializeField] private float intensity = 2.5f;
        [SerializeField] private float spotAngle = 75f;
        [SerializeField] private float innerSpotAngle = 40f;
        [SerializeField] private Color lightColor = new Color(1f, 0.95f, 0.85f); // Warm white
        [SerializeField] private bool enableShadows = true;
        [SerializeField] private LightShadows shadowType = LightShadows.Soft;

        [Header("Toggle")]
        [SerializeField] private KeyCode toggleKey = KeyCode.L;
        [SerializeField] private bool startEnabled = true;

        [Header("Audio")]
        [SerializeField] private AudioClip toggleSound;
        private AudioSource audioSource;

        // Runtime
        private Light headlampLight;
        private Transform cameraTransform;
        private GameObject headlampObject;

        public static PlayerHeadlamp Instance { get; private set; }

        /// <summary>
        /// The actual Light component. Used by UpgradeStation to modify range.
        /// </summary>
        public Light HeadlampLight => headlampLight;

        /// <summary>
        /// Current range of the headlamp light.
        /// </summary>
        public float Range
        {
            get => headlampLight != null ? headlampLight.range : baseRange;
            set
            {
                if (headlampLight != null)
                {
                    headlampLight.range = value;
                }
            }
        }

        /// <summary>
        /// Whether the headlamp is currently on.
        /// </summary>
        public bool IsOn => headlampLight != null && headlampLight.enabled;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                // Allow multiple instances on different players, but warn
                Debug.LogWarning("[PlayerHeadlamp] Multiple instances detected. Using newest.");
                Instance = this;
            }
        }

        private void Start()
        {
            FindCamera();
            CreateHeadlamp();
            SetupAudio();

            if (headlampLight != null)
            {
                headlampLight.enabled = startEnabled;
                Debug.Log($"[PlayerHeadlamp] Headlamp initialized. Range: {headlampLight.range}m, Type: {lightType}, Enabled: {startEnabled}");
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void FindCamera()
        {
            // Try to find camera in children (CameraHolder/Main Camera)
            var cameraHolder = transform.Find("CameraHolder");
            if (cameraHolder != null)
            {
                var mainCam = cameraHolder.Find("Main Camera");
                if (mainCam != null)
                {
                    cameraTransform = mainCam;
                    return;
                }
                // Use CameraHolder itself if no Main Camera child
                cameraTransform = cameraHolder;
                return;
            }

            // Try Camera.main
            if (Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
                return;
            }

            // Last resort: use this transform
            cameraTransform = transform;
            Debug.LogWarning("[PlayerHeadlamp] Could not find camera, attaching headlamp to player root.");
        }

        private void CreateHeadlamp()
        {
            if (cameraTransform == null)
            {
                Debug.LogError("[PlayerHeadlamp] No camera transform found, cannot create headlamp.");
                return;
            }

            // Check if headlamp already exists
            headlampObject = cameraTransform.Find("Headlamp")?.gameObject;
            if (headlampObject != null)
            {
                headlampLight = headlampObject.GetComponent<Light>();
                if (headlampLight != null)
                {
                    Debug.Log("[PlayerHeadlamp] Found existing Headlamp light.");
                    return;
                }
            }

            // Create new headlamp object
            headlampObject = new GameObject("Headlamp");
            headlampObject.transform.SetParent(cameraTransform, false);
            headlampObject.transform.localPosition = Vector3.zero;
            headlampObject.transform.localRotation = Quaternion.identity;

            // Create and configure the Light component
            headlampLight = headlampObject.AddComponent<Light>();
            headlampLight.type = lightType;
            headlampLight.range = baseRange;
            headlampLight.intensity = intensity;
            headlampLight.color = lightColor;

            if (lightType == LightType.Spot)
            {
                headlampLight.spotAngle = spotAngle;
                headlampLight.innerSpotAngle = innerSpotAngle;
            }

            if (enableShadows)
            {
                headlampLight.shadows = shadowType;
                headlampLight.shadowStrength = 0.8f;
                headlampLight.shadowBias = 0.05f;
                headlampLight.shadowNormalBias = 0.4f;
            }
            else
            {
                headlampLight.shadows = LightShadows.None;
            }

            // Set render mode for better performance
            headlampLight.renderMode = LightRenderMode.Auto;

            Debug.Log($"[PlayerHeadlamp] Created Headlamp light on {cameraTransform.name}");
        }

        private void SetupAudio()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null && toggleSound != null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f; // 2D sound
            }
        }

        private void Update()
        {
            // Handle toggle input
            if (Input.GetKeyDown(toggleKey))
            {
                Toggle();
            }
        }

        /// <summary>
        /// Toggle the headlamp on/off.
        /// </summary>
        public void Toggle()
        {
            if (headlampLight == null) return;

            headlampLight.enabled = !headlampLight.enabled;

            if (toggleSound != null && audioSource != null)
            {
                audioSource.PlayOneShot(toggleSound);
            }

            Debug.Log($"[PlayerHeadlamp] Headlamp toggled: {(headlampLight.enabled ? "ON" : "OFF")}");
        }

        /// <summary>
        /// Turn the headlamp on.
        /// </summary>
        public void TurnOn()
        {
            if (headlampLight != null)
            {
                headlampLight.enabled = true;
            }
        }

        /// <summary>
        /// Turn the headlamp off.
        /// </summary>
        public void TurnOff()
        {
            if (headlampLight != null)
            {
                headlampLight.enabled = false;
            }
        }

        /// <summary>
        /// Set the headlamp range (called by upgrade system).
        /// </summary>
        public void SetRange(float newRange)
        {
            if (headlampLight != null)
            {
                float oldRange = headlampLight.range;
                headlampLight.range = newRange;
                Debug.Log($"[PlayerHeadlamp] Range changed: {oldRange:F1}m -> {newRange:F1}m");
            }
        }

        /// <summary>
        /// Set the headlamp intensity.
        /// </summary>
        public void SetIntensity(float newIntensity)
        {
            if (headlampLight != null)
            {
                headlampLight.intensity = newIntensity;
            }
        }
    }
}
