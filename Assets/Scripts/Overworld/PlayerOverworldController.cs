using UnityEngine;
using UnityEngine.SceneManagement;
using AshenCrown.Core;
using AshenCrown.Audio;
using AshenCrown.UI;

namespace AshenCrown.Overworld
{
    /// <summary>
    /// Управление героем на локациях (Top-Down 2D) с использованием Rigidbody2D,
    /// Animator, триггеров взаимодействия и счетчика случайных энкаунтеров.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PlayerOverworldController : MonoBehaviour
    {
        [Header("Движение")]
        public float moveSpeed = 4.8f;

        [Header("Энкаунтеры")]
        [Range(0f, 100f)]
        public float encounterGauge = 0f;
        public float currentDangerRate = 0f;
        public int locationIndex = 1;

        [Header("Компоненты")]
        public Animator animator;
        public SpriteRenderer spriteRenderer;
        public ParticleSystem stepParticles;

        private Rigidbody2D rb;
        private Vector2 moveInput;
        private Vector2 lastMoveDir = Vector2.down;
        private Vector3 lastPosition;
        private OverworldInteractable currentInteractable;
        private bool controlsLocked = false;

        void Awake()
        {
            gameObject.tag = "Player";
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (animator == null) animator = GetComponent<Animator>();
        }

        void Start()
        {
            var session = GameSession.EnsureExists();
            session.currentLocationIndex = locationIndex;

            if (session.usePendingSpawn)
            {
                transform.position = session.pendingSpawnPosition;
                session.usePendingSpawn = false;
            }
            lastPosition = transform.position;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayExploreMusic(locationIndex);
            }
        }

        void Update()
        {
            if (controlsLocked || Time.timeScale == 0f)
            {
                moveInput = Vector2.zero;
                UpdateAnimator(false);
                return;
            }

            // Открытие меню персонажа на Tab или I
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I))
            {
                if (OverworldHUDController.Instance != null)
                {
                    OverworldHUDController.Instance.ToggleCharacterMenu();
                }
            }

            // Если открыто меню или диалог — не двигаемся
            if (OverworldHUDController.Instance != null && OverworldHUDController.Instance.IsModalOpen)
            {
                moveInput = Vector2.zero;
                UpdateAnimator(false);

                // Закрытие диалога/подсказки на Space/E/Escape
                if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                {
                    OverworldHUDController.Instance.CloseAllModals();
                }
                return;
            }

            // Считывание ввода (WASD / Стрелки)
            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            moveInput = new Vector2(x, y).normalized;

            if (moveInput.sqrMagnitude > 0.01f)
            {
                lastMoveDir = moveInput;
                if (spriteRenderer != null && Mathf.Abs(moveInput.x) > 0.1f)
                {
                    spriteRenderer.flipX = moveInput.x < 0f;
                }
            }

            UpdateAnimator(moveInput.sqrMagnitude > 0.01f);

            // Взаимодействие с объектами (E или Space)
            if ((Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)) && currentInteractable != null)
            {
                currentInteractable.Interact(this);
            }
        }

        void FixedUpdate()
        {
            rb.velocity = moveInput * moveSpeed;

            if (!controlsLocked && currentDangerRate > 0f && moveInput.sqrMagnitude > 0.01f)
            {
                float dist = Vector3.Distance(transform.position, lastPosition);
                encounterGauge += dist * currentDangerRate;

                if (encounterGauge >= 100f)
                {
                    encounterGauge = 0f;
                    TriggerRandomEncounter();
                }
            }
            lastPosition = transform.position;
        }

        private void UpdateAnimator(bool isMoving)
        {
            if (animator == null) return;
            animator.SetBool("IsMoving", isMoving);
            animator.SetFloat("MoveX", lastMoveDir.x);
            animator.SetFloat("MoveY", lastMoveDir.y);

            if (stepParticles != null)
            {
                var emission = stepParticles.emission;
                emission.enabled = isMoving;
            }
        }

        private void TriggerRandomEncounter()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(AudioManager.Instance.sfxEncounter);
            }
            if (Battle.ATBBattleManager.Instance != null)
            {
                SetControlsLocked(true);
                Battle.ATBBattleManager.Instance.StartRandomEncounter(locationIndex, () => SetControlsLocked(false));
            }
        }

        public void SetControlsLocked(bool locked)
        {
            controlsLocked = locked;
            if (locked && rb != null)
            {
                rb.velocity = Vector2.zero;
            }
        }

        public void SetInteractable(OverworldInteractable item)
        {
            currentInteractable = item;
            if (OverworldHUDController.Instance != null)
            {
                OverworldHUDController.Instance.SetPrompt(item != null ? item.GetPromptText() : "");
            }
        }

        public void ClearInteractable(OverworldInteractable item)
        {
            if (currentInteractable == item)
            {
                SetInteractable(null);
            }
        }
    }
}
