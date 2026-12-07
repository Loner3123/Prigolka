using UnityEngine;

namespace AshenCrown.Overworld
{
    /// <summary>
    /// Мягкое живое мерцание ореола света у костров, канделябров, порталов и фонаря героя.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class LightPulse2D : MonoBehaviour
    {
        public float minAlpha = 0.28f;
        public float maxAlpha = 0.46f;
        public float pulseSpeed = 3.2f;
        public float scaleWobble = 0.06f;

        private SpriteRenderer sr;
        private Color baseColor;
        private Vector3 baseScale;
        private float phase;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            baseColor = sr != null ? sr.color : Color.white;
            baseScale = transform.localScale;
            phase = Random.Range(0f, 10f);
        }

        void Update()
        {
            if (sr == null) return;
            float s = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed + phase);
            float n = 0.5f + 0.5f * Mathf.Sin(Time.time * (pulseSpeed * 2.3f) + phase * 1.7f);
            float mix = Mathf.Lerp(s, n, 0.35f);

            Color c = baseColor;
            c.a = Mathf.Lerp(minAlpha, maxAlpha, mix);
            sr.color = c;

            float sc = 1f + (mix - 0.5f) * scaleWobble;
            transform.localScale = baseScale * sc;
        }
    }
}
