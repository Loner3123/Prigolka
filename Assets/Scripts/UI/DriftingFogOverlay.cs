using UnityEngine;
using UnityEngine.UI;

namespace AshenCrown.UI
{
    /// <summary>
    /// Плавный дрейф текстуры тумана по экрану (использует seamless RichFog из Black Souls II).
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class DriftingFogOverlay : MonoBehaviour
    {
        public Vector2 scrollSpeed = new Vector2(0.018f, 0.008f);
        private RawImage raw;
        private Rect uv;

        void Awake()
        {
            raw = GetComponent<RawImage>();
            if (raw != null) uv = raw.uvRect;
        }

        void Update()
        {
            if (raw == null) return;
            uv.x += scrollSpeed.x * Time.unscaledDeltaTime;
            uv.y += scrollSpeed.y * Time.unscaledDeltaTime;
            raw.uvRect = uv;
        }
    }
}
