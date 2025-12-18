using UnityEngine;
using UnityEngine.Events;
using System.Collections;
using System.Collections.Generic;

namespace UnderTheFloor.Tools
{
    public class HeldToolController : MonoBehaviour
    {
        [Header("Tool Position")]
        [SerializeField] private Transform toolHolder;
        [SerializeField] private Vector3 toolOffset = new Vector3(0.3f, -0.2f, 0.5f);
        [SerializeField] private Vector3 toolRotation = new Vector3(0f, -15f, 0f);

        [Header("Sway Settings")]
        [SerializeField] private bool enableSway = true;
        [SerializeField] private float swayAmount = 0.02f;
        [SerializeField] private float maxSwayAmount = 0.06f;
        [SerializeField] private float swaySmoothness = 6f;
        [SerializeField] private float swayRotationAmount = 4f;

        [Header("Bob Settings")]
        [SerializeField] private bool enableBob = true;
        [SerializeField] private float bobSpeed = 10f;
        [SerializeField] private float bobAmount = 0.05f;

        [Header("Animation")]
        [SerializeField] private float equipDuration = 0.3f;
        [SerializeField] private float unequipDuration = 0.2f;
        [SerializeField] private AnimationCurve equipCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        [Header("Tool Prefabs")]
        [SerializeField] private List<ToolVisualData> toolPrefabs = new List<ToolVisualData>();

        [Header("Debug - First Person Tool Transform")]
        [Tooltip("When true, forces the shovel to stay at a fixed position in front of the camera every frame")]
        public bool debugLockToolTransform = true;
        [Tooltip("Local position of tool relative to ToolHolder (adjust X=right, Y=up, Z=forward)")]
        public Vector3 debugLocalPosition = new Vector3(0.5f, -0.4f, 0.8f);
        [Tooltip("Local rotation of tool (adjust to angle the shovel naturally)")]
        public Vector3 debugLocalEulerAngles = new Vector3(15f, 215f, 0f);
        [Tooltip("Local scale of tool (smaller = further away feel)")]
        public Vector3 debugLocalScale = new Vector3(0.5f, 0.5f, 0.5f);

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip equipSound;
        [SerializeField] private AudioClip unequipSound;

        public static HeldToolController Instance { get; private set; }

        // Events
        public UnityAction<ToolData> OnToolEquipped;
        public UnityAction OnToolUnequipped;
        public UnityAction OnDigAnimationHit;

        private ToolVisual currentToolVisual;
        private ToolData currentToolData;
        private Transform currentToolTransform; // Reference to the actual shovel visual transform
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private Vector3 swayPosition;
        private Vector3 swayRotation;
        private float bobTimer;
        private bool isEquipping;
        private bool isDigging;
        private List<GameObject> templatePrefabs = new List<GameObject>(); // Store templates for cleanup

        private void Awake()
        {
            // Check if existing Instance is still valid (not destroyed)
            if (Instance != null && Instance.gameObject == null)
            {
                Instance = null;
            }

            if (Instance == null)
            {
                Instance = this;
                Debug.Log($"[HeldToolController] Instance created on {gameObject.name}");
            }
            else if (Instance != this)
            {
                // IMPORTANT: Only destroy THIS COMPONENT, not the entire Player GameObject!
                Debug.LogWarning($"[HeldToolController] Duplicate found, destroying only this component (not Player). Existing instance on: {Instance.gameObject.name}");
                Destroy(this);
                return;
            }

            // CRITICAL: Clean up any stray ShovelVisual objects from previous runs
            CleanupStrayShovelVisuals();

            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }

            // NOTE: SetupToolHolder moved to Start() to ensure Camera.main exists
            // (PlayerSetup.Start creates the camera, which runs before our Start)
        }

        private void CleanupStrayShovelVisuals()
        {
            // Find and destroy any ShovelVisual objects that are NOT children of a ToolHolder
            GameObject[] allObjects = GameObject.FindObjectsOfType<GameObject>(true);
            int destroyedCount = 0;

            foreach (GameObject obj in allObjects)
            {
                if (obj != null && obj.name == "ShovelVisual")
                {
                    // Check if it's parented to a ToolHolder - if not, destroy it
                    bool isUnderToolHolder = false;
                    Transform parent = obj.transform.parent;
                    while (parent != null)
                    {
                        if (parent.name == "ToolHolder")
                        {
                            isUnderToolHolder = true;
                            break;
                        }
                        parent = parent.parent;
                    }

                    if (!isUnderToolHolder)
                    {
                        Debug.Log($"[HeldToolController] Destroying stray ShovelVisual: {obj.name} (was at scene root or wrong parent)");
                        DestroyImmediate(obj);
                        destroyedCount++;
                    }
                }
            }

            if (destroyedCount > 0)
            {
                Debug.Log($"[HeldToolController] Cleaned up {destroyedCount} stray ShovelVisual objects");
            }
        }

        private void Start()
        {
            // CRITICAL: Setup ToolHolder first - must be done in Start to ensure Camera.main exists
            // (PlayerSetup.Start creates the camera which may run in same frame)
            SetupToolHolder();

            // Subscribe to inventory events
            var inventory = Inventory.InventorySystem.Instance;
            if (inventory != null)
            {
                GameEvents.OnToolEquipped += OnInventoryToolEquipped;
            }

            // If no tool prefabs assigned, create default runtime visuals
            if (toolPrefabs.Count == 0)
            {
                CreateDefaultToolPrefabs();
            }

            // Give player a default Wooden Shovel if they have none
            StartCoroutine(GiveDefaultToolDelayed());
        }

        private System.Collections.IEnumerator GiveDefaultToolDelayed()
        {
            // Wait for systems to initialize and toolHolder to be ready
            yield return null;
            yield return null; // Extra frame for safety

            // Ensure toolHolder is setup (might have failed earlier if camera wasn't ready)
            if (toolHolder == null)
            {
                Debug.LogWarning("[HeldToolController] ToolHolder still null after Start - retrying setup");
                SetupToolHolder();
            }

            var inventory = Inventory.InventorySystem.Instance;
            if (inventory == null)
            {
                Debug.LogError("[HeldToolController] InventorySystem not found!");
                // Even without inventory, force a visual
                EnsureDefaultShovelVisual();
                yield break;
            }

            if (inventory.CurrentTool == null && inventory.OwnedTools.Count == 0)
            {
                Debug.Log("[HeldToolController] No tools owned - adding default Wooden Shovel");
                ToolData woodenShovel = CreateDefaultWoodenShovelData();
                inventory.AddTool(woodenShovel);
            }
            else
            {
                Debug.Log($"[HeldToolController] Player already has tool: {inventory.CurrentTool?.toolName ?? "none equipped"}");
            }

            // Wait one more frame for any equip events to fire
            yield return null;

            // CRITICAL SAFETY CHECK: If ToolHolder has no children, force-instantiate the shovel visual
            // This handles the case where InventorySystem thinks a tool is equipped but no visual exists
            EnsureDefaultShovelVisual();
        }

        private ToolData CreateDefaultWoodenShovelData()
        {
            return new ToolData
            {
                toolName = "Wooden Shovel",
                tier = 1,
                digSpeed = 1f,
                durability = 100,
                maxDurability = 100,
                maxDepth = 5
            };
        }

        private void EnsureDefaultShovelVisual()
        {
            // Safety check - ensure toolHolder exists
            if (toolHolder == null)
            {
                Debug.LogWarning("[HeldToolController] EnsureDefaultShovelVisual: toolHolder is null, attempting setup");
                SetupToolHolder();
                if (toolHolder == null)
                {
                    Debug.LogError("[HeldToolController] EnsureDefaultShovelVisual: Failed to create toolHolder!");
                    return;
                }
            }

            // Check if ToolHolder already has a child (existing visual)
            if (toolHolder.childCount > 0)
            {
                Debug.Log($"[HeldToolController] EnsureDefaultShovelVisual: ToolHolder already has {toolHolder.childCount} child(ren), skipping");
                return;
            }

            Debug.Log("[HeldToolController] EnsureDefaultShovelVisual: No visual found under ToolHolder - force-creating Wooden Shovel");

            // Find the Wooden Shovel prefab template
            ToolVisualData woodenShovelData = toolPrefabs.Find(t => t.toolName == "Wooden Shovel");
            if (woodenShovelData == null || woodenShovelData.prefab == null)
            {
                Debug.LogError("[HeldToolController] EnsureDefaultShovelVisual: Wooden Shovel prefab not found!");
                return;
            }

            // Instantiate the shovel visual under ToolHolder
            GameObject shovelVisual = Instantiate(woodenShovelData.prefab, toolHolder);
            shovelVisual.name = "ShovelVisual";
            shovelVisual.SetActive(true);

            // Store reference to the transform for debug locking
            currentToolTransform = shovelVisual.transform;

            // Set transform values for good visibility in first-person view
            currentToolTransform.localPosition = debugLocalPosition;
            currentToolTransform.localEulerAngles = debugLocalEulerAngles;
            currentToolTransform.localScale = debugLocalScale;

            // Get or add ToolVisual component
            currentToolVisual = shovelVisual.GetComponent<ToolVisual>();
            if (currentToolVisual == null)
            {
                currentToolVisual = shovelVisual.AddComponent<ToolVisual>();
            }

            // Set currentToolData
            currentToolData = CreateDefaultWoodenShovelData();

            // Log detailed transform info
            Debug.Log($"[HeldToolController] Instantiated Wooden Shovel visual under ToolHolder");
            Debug.Log($"[HeldToolController] Initial shovel local transform - pos: {currentToolTransform.localPosition}, rot: {currentToolTransform.localEulerAngles}, scale: {currentToolTransform.localScale}");
            Debug.Log($"[HeldToolController] ToolHolder world position: {toolHolder.position}, ToolHolder parent: {toolHolder.parent?.name ?? "NULL"}");

            // Verify hierarchy
            string hierarchyPath = GetHierarchyPath(shovelVisual.transform);
            Debug.Log($"[HeldToolController] Shovel visual hierarchy path: {hierarchyPath}");
            Debug.Log($"[HeldToolController] debugLockToolTransform is {(debugLockToolTransform ? "ENABLED" : "disabled")} - shovel will be locked in place");
        }

        private void CreateDefaultToolPrefabs()
        {
            Debug.Log("[HeldToolController] Creating default tool prefabs at runtime");

            // Create Wooden Shovel visual data
            ToolVisualData woodenShovelData = new ToolVisualData
            {
                toolName = "Wooden Shovel",
                tier = 1,
                prefab = CreateShovelPrefab("WoodenShovel_Template", new Color(0.6f, 0.4f, 0.2f), new Color(0.5f, 0.5f, 0.5f)),
                providesLight = false
            };
            toolPrefabs.Add(woodenShovelData);

            // Create Iron Shovel visual data (tier 2)
            ToolVisualData ironShovelData = new ToolVisualData
            {
                toolName = "Iron Shovel",
                tier = 2,
                prefab = CreateShovelPrefab("IronShovel_Template", new Color(0.5f, 0.35f, 0.2f), new Color(0.7f, 0.7f, 0.75f)),
                providesLight = false
            };
            toolPrefabs.Add(ironShovelData);

            // Create Steel Shovel visual data (tier 3)
            ToolVisualData steelShovelData = new ToolVisualData
            {
                toolName = "Steel Shovel",
                tier = 3,
                prefab = CreateShovelPrefab("SteelShovel_Template", new Color(0.4f, 0.3f, 0.15f), new Color(0.85f, 0.85f, 0.9f)),
                providesLight = true,
                lightRange = 3f,
                lightColor = new Color(1f, 0.95f, 0.8f)
            };
            toolPrefabs.Add(steelShovelData);

            Debug.Log($"[HeldToolController] Created {toolPrefabs.Count} tool prefab templates");
        }

        private GameObject CreateShovelPrefab(string templateName, Color handleColor, Color headColor)
        {
            // Create parent object - parent it under THIS controller to keep it out of scene root
            GameObject shovel = new GameObject(templateName);
            shovel.transform.SetParent(transform); // Parent under HeldToolController
            shovel.SetActive(false); // Keep inactive - it's a prefab template

            // Track for cleanup
            templatePrefabs.Add(shovel);

            // Create handle (cylinder)
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "Handle";
            handle.transform.SetParent(shovel.transform);
            handle.transform.localPosition = new Vector3(0f, 0f, 0f);
            handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // Point forward
            handle.transform.localScale = new Vector3(0.04f, 0.25f, 0.04f); // Thin, long handle

            // Remove collider from handle IMMEDIATELY
            Collider handleCol = handle.GetComponent<Collider>();
            if (handleCol != null) DestroyImmediate(handleCol);

            // Set handle material
            Renderer handleRenderer = handle.GetComponent<Renderer>();
            handleRenderer.material = CreateSimpleMaterial(handleColor);

            // Create shovel head (flattened cube)
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "Head";
            head.transform.SetParent(shovel.transform);
            head.transform.localPosition = new Vector3(0f, 0f, 0.3f); // At end of handle
            head.transform.localRotation = Quaternion.Euler(15f, 0f, 0f); // Slight angle
            head.transform.localScale = new Vector3(0.12f, 0.02f, 0.15f); // Wide, flat

            // Remove collider from head IMMEDIATELY
            Collider headCol = head.GetComponent<Collider>();
            if (headCol != null) DestroyImmediate(headCol);

            // Set head material
            Renderer headRenderer = head.GetComponent<Renderer>();
            headRenderer.material = CreateSimpleMaterial(headColor);

            // Add ToolVisual component and configure its references
            ToolVisual visual = shovel.AddComponent<ToolVisual>();
            ConfigureToolVisual(visual, handle.transform, head.transform);

            return shovel;
        }

        private void ConfigureToolVisual(ToolVisual visual, Transform handle, Transform head)
        {
            // Use reflection to set the serialized private fields
            System.Type type = typeof(ToolVisual);

            System.Reflection.FieldInfo handleField = type.GetField("toolHandle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (handleField != null)
            {
                handleField.SetValue(visual, handle);
            }

            System.Reflection.FieldInfo headField = type.GetField("toolHead", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (headField != null)
            {
                headField.SetValue(visual, head);
            }

            Debug.Log($"[HeldToolController] Configured ToolVisual with Handle and Head references");
        }

        private Material CreateSimpleMaterial(Color color)
        {
            // Try URP Lit shader first, fall back to Standard
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material mat = new Material(shader);
            mat.SetColor("_BaseColor", color); // URP uses _BaseColor
            mat.color = color; // Standard uses color
            mat.SetFloat("_Smoothness", 0.3f);
            return mat;
        }

        private void OnDestroy()
        {
            GameEvents.OnToolEquipped -= OnInventoryToolEquipped;
        }

        private void Update()
        {
            if (currentToolVisual == null) return;

            if (enableSway)
            {
                ApplySway();
            }

            if (enableBob && IsPlayerMoving())
            {
                ApplyBob();
            }

            ApplyTransforms();
        }

        private void LateUpdate()
        {
            // Debug lock: Force the shovel to stay at a fixed position every frame
            if (!debugLockToolTransform) return;
            if (currentToolTransform == null) return;

            // Force-lock the local transform every frame to prevent any script/animation from moving it
            currentToolTransform.localPosition = debugLocalPosition;
            currentToolTransform.localEulerAngles = debugLocalEulerAngles;
            currentToolTransform.localScale = debugLocalScale;

            // Re-activate if something disabled it
            if (!currentToolTransform.gameObject.activeSelf)
            {
                Debug.LogWarning("[HeldToolController] LateUpdate: Shovel visual was inactive, re-activating it!");
                currentToolTransform.gameObject.SetActive(true);
            }
        }

        private void SetupToolHolder()
        {
            if (toolHolder == null)
            {
                // Create tool holder as child of camera
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    // Check if ToolHolder already exists under camera
                    Transform existingHolder = mainCam.transform.Find("ToolHolder");
                    if (existingHolder != null)
                    {
                        toolHolder = existingHolder;
                        Debug.Log($"[HeldToolController] Found existing ToolHolder under camera");
                    }
                    else
                    {
                        GameObject holder = new GameObject("ToolHolder");
                        holder.transform.SetParent(mainCam.transform);
                        holder.transform.localPosition = toolOffset;
                        holder.transform.localRotation = Quaternion.Euler(toolRotation);
                        toolHolder = holder.transform;
                        Debug.Log($"[HeldToolController] Created new ToolHolder under camera");
                    }
                }
                else
                {
                    Debug.LogError("[HeldToolController] No Main Camera found! Cannot create ToolHolder.");
                }
            }

            if (toolHolder != null)
            {
                initialPosition = toolHolder.localPosition;
                initialRotation = toolHolder.localRotation;

                // Log the full hierarchy path for debugging
                string hierarchyPath = GetHierarchyPath(toolHolder);
                Debug.Log($"[HeldToolController] ToolHolder ready at path: {hierarchyPath}");
                Debug.Log($"[HeldToolController] ToolHolder localPosition: {toolHolder.localPosition}, localRotation: {toolHolder.localRotation.eulerAngles}");
            }
        }

        private string GetHierarchyPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private void OnInventoryToolEquipped(ToolData tool)
        {
            EquipTool(tool);
        }

        public void EquipTool(ToolData toolData)
        {
            if (isEquipping) return;

            StartCoroutine(EquipToolCoroutine(toolData));
        }

        private IEnumerator EquipToolCoroutine(ToolData toolData)
        {
            isEquipping = true;

            // Unequip current tool first
            if (currentToolVisual != null)
            {
                yield return StartCoroutine(UnequipCurrentTool());
            }

            // Ensure toolHolder exists
            if (toolHolder == null)
            {
                Debug.LogError("[HeldToolController] EquipTool failed - toolHolder is null!");
                SetupToolHolder();
                if (toolHolder == null)
                {
                    isEquipping = false;
                    yield break;
                }
            }

            // Find matching prefab
            ToolVisualData visualData = toolPrefabs.Find(t => t.toolName == toolData.toolName);
            if (visualData == null)
            {
                // Use default based on tier
                visualData = toolPrefabs.Find(t => t.tier == toolData.tier);
            }

            if (visualData == null || visualData.prefab == null)
            {
                Debug.LogError($"[HeldToolController] No prefab found for tool: {toolData.toolName} (tier {toolData.tier})");
                isEquipping = false;
                yield break;
            }

            // Instantiate new tool - MUST be parented to toolHolder
            GameObject toolObj = Instantiate(visualData.prefab, toolHolder);
            toolObj.name = "ShovelVisual"; // Consistent naming
            toolObj.SetActive(true); // Make sure it's active!

            // Store reference and apply debug transform
            currentToolTransform = toolObj.transform;
            currentToolTransform.localPosition = debugLocalPosition;
            currentToolTransform.localEulerAngles = debugLocalEulerAngles;
            currentToolTransform.localScale = debugLocalScale;

            // Log where it was parented
            string parentPath = GetHierarchyPath(toolObj.transform);
            Debug.Log($"[HeldToolController] Shovel instantiated at path: {parentPath}");
            Debug.Log($"[HeldToolController] Shovel parent: {toolObj.transform.parent?.name ?? "NULL"}");
            Debug.Log($"[HeldToolController] Shovel local transform - pos: {currentToolTransform.localPosition}, rot: {currentToolTransform.localEulerAngles}, scale: {currentToolTransform.localScale}");

            currentToolVisual = toolObj.GetComponent<ToolVisual>();
            if (currentToolVisual == null)
            {
                currentToolVisual = toolObj.AddComponent<ToolVisual>();
                Debug.Log("[HeldToolController] Added ToolVisual component to instantiated shovel");
            }

            currentToolData = toolData;

            // Play equip animation
            yield return StartCoroutine(PlayEquipAnimation());

            // Play sound
            if (equipSound != null && audioSource != null)
            {
                audioSource.PlayOneShot(equipSound);
            }

            currentToolVisual.PlayEquipAnimation();
            OnToolEquipped?.Invoke(toolData);

            Debug.Log($"[HeldToolController] Tool equipped: {toolData.toolName}");

            isEquipping = false;
        }

        private IEnumerator UnequipCurrentTool()
        {
            if (currentToolVisual != null)
            {
                currentToolVisual.PlayUnequipAnimation();

                if (unequipSound != null && audioSource != null)
                {
                    audioSource.PlayOneShot(unequipSound);
                }

                yield return StartCoroutine(PlayUnequipAnimation());

                Destroy(currentToolVisual.gameObject);
                currentToolVisual = null;
                currentToolData = null;
                currentToolTransform = null;

                OnToolUnequipped?.Invoke();
            }
        }

        private IEnumerator PlayEquipAnimation()
        {
            if (toolHolder == null) yield break;

            Vector3 startPos = initialPosition + Vector3.down * 0.3f;
            Vector3 endPos = initialPosition;

            float elapsed = 0f;
            while (elapsed < equipDuration)
            {
                elapsed += Time.deltaTime;
                float t = equipCurve.Evaluate(elapsed / equipDuration);
                toolHolder.localPosition = Vector3.Lerp(startPos, endPos, t);
                yield return null;
            }

            toolHolder.localPosition = endPos;
        }

        private IEnumerator PlayUnequipAnimation()
        {
            if (toolHolder == null) yield break;

            Vector3 startPos = toolHolder.localPosition;
            Vector3 endPos = initialPosition + Vector3.down * 0.3f;

            float elapsed = 0f;
            while (elapsed < unequipDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / unequipDuration;
                toolHolder.localPosition = Vector3.Lerp(startPos, endPos, t);
                yield return null;
            }
        }

        public void StartDigging()
        {
            if (currentToolVisual != null && !isDigging)
            {
                isDigging = true;
                currentToolVisual.PlayDigAnimation();
            }
        }

        public void StopDigging()
        {
            if (currentToolVisual != null && isDigging)
            {
                isDigging = false;
                currentToolVisual.PlayIdleAnimation();
            }
        }

        public void TriggerDigHit()
        {
            OnDigAnimationHit?.Invoke();
        }

        private void ApplySway()
        {
            float mouseX = Input.GetAxis("Mouse X");
            float mouseY = Input.GetAxis("Mouse Y");

            // Position sway
            float swayX = Mathf.Clamp(-mouseX * swayAmount, -maxSwayAmount, maxSwayAmount);
            float swayY = Mathf.Clamp(-mouseY * swayAmount, -maxSwayAmount, maxSwayAmount);

            Vector3 targetSwayPos = new Vector3(swayX, swayY, 0);
            swayPosition = Vector3.Lerp(swayPosition, targetSwayPos, Time.deltaTime * swaySmoothness);

            // Rotation sway
            float rotX = Mathf.Clamp(-mouseY * swayRotationAmount, -swayRotationAmount, swayRotationAmount);
            float rotY = Mathf.Clamp(mouseX * swayRotationAmount, -swayRotationAmount, swayRotationAmount);

            Vector3 targetSwayRot = new Vector3(rotX, rotY, 0);
            swayRotation = Vector3.Lerp(swayRotation, targetSwayRot, Time.deltaTime * swaySmoothness);
        }

        private void ApplyBob()
        {
            bobTimer += Time.deltaTime * bobSpeed;

            float bobX = Mathf.Cos(bobTimer) * bobAmount * 0.5f;
            float bobY = Mathf.Sin(bobTimer * 2) * bobAmount;

            swayPosition += new Vector3(bobX, bobY, 0);
        }

        private void ApplyTransforms()
        {
            if (toolHolder == null) return;

            toolHolder.localPosition = initialPosition + swayPosition;
            toolHolder.localRotation = initialRotation * Quaternion.Euler(swayRotation);
        }

        private bool IsPlayerMoving()
        {
            var controller = Player.FirstPersonController.Instance;
            if (controller == null) return false;

            float h = Input.GetAxis("Horizontal");
            float v = Input.GetAxis("Vertical");

            return (Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f) && controller.IsGrounded;
        }

        public ToolData GetCurrentTool()
        {
            return currentToolData;
        }

        public bool HasToolEquipped()
        {
            return currentToolVisual != null;
        }

        public float GetDigSpeedModifier()
        {
            if (currentToolData == null) return 1f;
            return currentToolData.digSpeed;
        }
    }

    [System.Serializable]
    public class ToolVisualData
    {
        public string toolName;
        public int tier;
        public GameObject prefab;
        public bool providesLight;
        public float lightRange = 5f;
        public Color lightColor = Color.yellow;
    }
}
