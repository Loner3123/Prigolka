using UnityEngine;

namespace AshenCrown.Overworld
{
    /// <summary>
    /// Сортирует глубину 2D-спрайтов по оси Y (2.5D перспектива как в классических JRPG):
    /// герой проходит за деревьями/колоннами сверху и перед ними снизу.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class YSortRenderer : MonoBehaviour
    {
        public bool isStaticProp = false;
        public int baseOrder = 1000;
        public float yOffset = 0f;

        private SpriteRenderer sr;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
        }

        void Start()
        {
            UpdateOrder();
        }

        void LateUpdate()
        {
            if (!isStaticProp)
            {
                UpdateOrder();
            }
        }

        public void UpdateOrder()
        {
            if (sr == null) return;
            sr.sortingOrder = baseOrder - Mathf.RoundToInt((transform.position.y + yOffset) * 50f);
        }
    }
}
