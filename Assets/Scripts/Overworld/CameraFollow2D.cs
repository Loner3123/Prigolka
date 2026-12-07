using UnityEngine;

namespace AshenCrown.Overworld
{
    /// <summary>
    /// Плавное следование камеры за героем с ограничением границ карты и эффектом тряски.
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        public Transform target;
        public float smoothSpeed = 8f;
        public Vector2 minBounds = new Vector2(-10f, -6f);
        public Vector2 maxBounds = new Vector2(10f, 6f);

        private float shakeTimer = 0f;
        private float shakeMagnitude = 0.15f;

        void LateUpdate()
        {
            if (target == null) return;

            float targetX = Mathf.Clamp(target.position.x, minBounds.x, maxBounds.x);
            float targetY = Mathf.Clamp(target.position.y, minBounds.y, maxBounds.y);
            Vector3 desired = new Vector3(targetX, targetY, -10f);
            Vector3 smoothed = Vector3.Lerp(transform.position, desired, smoothSpeed * Time.deltaTime);

            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.unscaledDeltaTime;
                smoothed += (Vector3)(Random.insideUnitCircle * shakeMagnitude);
            }

            transform.position = smoothed;
        }

        public void TriggerShake(float duration = 0.2f, float magnitude = 0.18f)
        {
            shakeTimer = duration;
            shakeMagnitude = magnitude;
        }
    }
}
