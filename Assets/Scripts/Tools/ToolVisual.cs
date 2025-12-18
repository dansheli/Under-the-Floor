using UnityEngine;
using System.Collections;

namespace UnderTheFloor.Tools
{
    public class ToolVisual : MonoBehaviour
    {
        [Header("Animation Settings")]
        [SerializeField] private float idleSwaySpeed = 1f;
        [SerializeField] private float idleSwayAmount = 0.01f;
        [SerializeField] private float digAnimationSpeed = 8f;
        [SerializeField] private float digSwingAngle = 45f;
        [SerializeField] private float equipBobAmount = 0.1f;

        [Header("Tool Parts")]
        [SerializeField] private Transform toolHead;
        [SerializeField] private Transform toolHandle;
        [SerializeField] private Light toolLight;
        [SerializeField] private ParticleSystem trailParticles;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip[] digSounds;
        [SerializeField] private AudioClip[] hitSounds;
        [SerializeField] private AudioClip swingSound;

        private Vector3 initialLocalPosition;
        private Quaternion initialLocalRotation;
        private Coroutine currentAnimation;
        private bool isDigging;
        private float idleTimer;

        private void Awake()
        {
            initialLocalPosition = transform.localPosition;
            initialLocalRotation = transform.localRotation;

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                    audioSource.spatialBlend = 0f; // 2D sound for held tool
                }
            }
        }

        private void Update()
        {
            if (!isDigging)
            {
                ApplyIdleSway();
            }
        }

        private void ApplyIdleSway()
        {
            idleTimer += Time.deltaTime * idleSwaySpeed;

            // Subtle idle sway
            float swayX = Mathf.Sin(idleTimer) * idleSwayAmount;
            float swayY = Mathf.Sin(idleTimer * 0.7f) * idleSwayAmount * 0.5f;

            Vector3 targetPos = initialLocalPosition + new Vector3(swayX, swayY, 0);
            transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, Time.deltaTime * 5f);
        }

        public void PlayEquipAnimation()
        {
            if (currentAnimation != null)
            {
                StopCoroutine(currentAnimation);
            }
            currentAnimation = StartCoroutine(EquipAnimationCoroutine());
        }

        public void PlayUnequipAnimation()
        {
            if (currentAnimation != null)
            {
                StopCoroutine(currentAnimation);
            }
            currentAnimation = StartCoroutine(UnequipAnimationCoroutine());
        }

        public void PlayDigAnimation()
        {
            if (currentAnimation != null)
            {
                StopCoroutine(currentAnimation);
            }
            isDigging = true;
            currentAnimation = StartCoroutine(DigAnimationCoroutine());
        }

        public void PlayIdleAnimation()
        {
            if (currentAnimation != null)
            {
                StopCoroutine(currentAnimation);
            }
            isDigging = false;
            currentAnimation = StartCoroutine(ReturnToIdleCoroutine());
        }

        public void PlayHitEffect()
        {
            // Play hit sound
            if (hitSounds != null && hitSounds.Length > 0 && audioSource != null)
            {
                AudioClip clip = hitSounds[Random.Range(0, hitSounds.Length)];
                audioSource.pitch = Random.Range(0.9f, 1.1f);
                audioSource.PlayOneShot(clip);
            }

            // Shake effect
            StartCoroutine(HitShakeCoroutine());
        }

        private IEnumerator EquipAnimationCoroutine()
        {
            // Start from below
            Vector3 startPos = initialLocalPosition + Vector3.down * equipBobAmount;
            Quaternion startRot = initialLocalRotation * Quaternion.Euler(-20f, 0f, 0f);

            transform.localPosition = startPos;
            transform.localRotation = startRot;

            float duration = 0.3f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = EaseOutBack(elapsed / duration);

                transform.localPosition = Vector3.Lerp(startPos, initialLocalPosition, t);
                transform.localRotation = Quaternion.Slerp(startRot, initialLocalRotation, t);

                yield return null;
            }

            transform.localPosition = initialLocalPosition;
            transform.localRotation = initialLocalRotation;
            currentAnimation = null;
        }

        private IEnumerator UnequipAnimationCoroutine()
        {
            Vector3 startPos = transform.localPosition;
            Quaternion startRot = transform.localRotation;
            Vector3 endPos = initialLocalPosition + Vector3.down * equipBobAmount + Vector3.right * 0.1f;
            Quaternion endRot = initialLocalRotation * Quaternion.Euler(20f, 30f, 0f);

            float duration = 0.2f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                transform.localPosition = Vector3.Lerp(startPos, endPos, t);
                transform.localRotation = Quaternion.Slerp(startRot, endRot, t);

                yield return null;
            }

            currentAnimation = null;
        }

        private IEnumerator DigAnimationCoroutine()
        {
            // Play swing sound
            if (swingSound != null && audioSource != null)
            {
                audioSource.PlayOneShot(swingSound, 0.5f);
            }

            while (isDigging)
            {
                // Swing down
                yield return StartCoroutine(SwingCoroutine(true));

                // Trigger hit at the bottom of swing
                TriggerDigHit();

                // Swing up
                yield return StartCoroutine(SwingCoroutine(false));

                // Brief pause at top
                yield return new WaitForSeconds(0.1f);
            }

            currentAnimation = null;
        }

        private IEnumerator SwingCoroutine(bool swingDown)
        {
            Quaternion startRot = transform.localRotation;
            Quaternion targetRot;

            if (swingDown)
            {
                // Swing down and forward
                targetRot = initialLocalRotation * Quaternion.Euler(digSwingAngle, 0f, 0f);
            }
            else
            {
                // Return to ready position
                targetRot = initialLocalRotation * Quaternion.Euler(-10f, 0f, 0f);
            }

            float duration = swingDown ? 0.15f : 0.25f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime * digAnimationSpeed;
                float t = swingDown ? EaseInQuad(elapsed / duration) : EaseOutQuad(elapsed / duration);

                transform.localRotation = Quaternion.Slerp(startRot, targetRot, t);

                // Add slight position movement
                float posOffset = swingDown ? Mathf.Lerp(0f, -0.05f, t) : Mathf.Lerp(-0.05f, 0f, t);
                transform.localPosition = initialLocalPosition + Vector3.forward * posOffset;

                yield return null;
            }

            transform.localRotation = targetRot;
        }

        private IEnumerator ReturnToIdleCoroutine()
        {
            Vector3 startPos = transform.localPosition;
            Quaternion startRot = transform.localRotation;

            float duration = 0.3f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = EaseOutQuad(elapsed / duration);

                transform.localPosition = Vector3.Lerp(startPos, initialLocalPosition, t);
                transform.localRotation = Quaternion.Slerp(startRot, initialLocalRotation, t);

                yield return null;
            }

            transform.localPosition = initialLocalPosition;
            transform.localRotation = initialLocalRotation;
            currentAnimation = null;
        }

        private IEnumerator HitShakeCoroutine()
        {
            Vector3 originalPos = transform.localPosition;
            float shakeDuration = 0.1f;
            float shakeAmount = 0.02f;
            float elapsed = 0f;

            while (elapsed < shakeDuration)
            {
                elapsed += Time.deltaTime;
                float x = Random.Range(-shakeAmount, shakeAmount);
                float y = Random.Range(-shakeAmount, shakeAmount);

                transform.localPosition = originalPos + new Vector3(x, y, 0);
                yield return null;
            }

            transform.localPosition = originalPos;
        }

        private void TriggerDigHit()
        {
            // Play dig sound
            if (digSounds != null && digSounds.Length > 0 && audioSource != null)
            {
                AudioClip clip = digSounds[Random.Range(0, digSounds.Length)];
                audioSource.pitch = Random.Range(0.9f, 1.1f);
                audioSource.PlayOneShot(clip);
            }

            // Emit particles
            if (trailParticles != null)
            {
                trailParticles.Emit(5);
            }

            // Notify controller
            HeldToolController.Instance?.TriggerDigHit();
        }

        public void SetLightEnabled(bool enabled)
        {
            if (toolLight != null)
            {
                toolLight.enabled = enabled;
            }
        }

        public void SetLightColor(Color color)
        {
            if (toolLight != null)
            {
                toolLight.color = color;
            }
        }

        public void SetLightRange(float range)
        {
            if (toolLight != null)
            {
                toolLight.range = range;
            }
        }

        // Easing functions
        private float EaseOutBack(float t)
        {
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        private float EaseInQuad(float t)
        {
            return t * t;
        }

        private float EaseOutQuad(float t)
        {
            return 1f - (1f - t) * (1f - t);
        }
    }
}
