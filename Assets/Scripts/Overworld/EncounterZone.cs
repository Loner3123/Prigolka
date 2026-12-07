using UnityEngine;

namespace AshenCrown.Overworld
{
    /// <summary>
    /// Триггерная зона случайных энкаунтеров (как высокая трава в Pokemon или тёмные залы в Fear & Hunger).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class EncounterZone : MonoBehaviour
    {
        [Tooltip("Сколько % опасности добавляется за 1 метр ходьбы")]
        public float dangerRatePerUnit = 11f;

        void Awake()
        {
            var col = GetComponent<Collider2D>();
            col.isTrigger = true;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponent<PlayerOverworldController>();
            if (player != null)
            {
                player.currentDangerRate = dangerRatePerUnit;
            }
        }

        void OnTriggerExit2D(Collider2D other)
        {
            var player = other.GetComponent<PlayerOverworldController>();
            if (player != null)
            {
                player.currentDangerRate = 0f;
            }
        }
    }
}
