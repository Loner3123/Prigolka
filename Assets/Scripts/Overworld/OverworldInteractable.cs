using UnityEngine;
using AshenCrown.Core;
using AshenCrown.Audio;
using AshenCrown.UI;
using AshenCrown.Battle;

namespace AshenCrown.Overworld
{
    public enum InteractableKind
    {
        Chest,
        Bonfire,
        LoreNote,
        RelicShrine,
        BossEncounter,
        LocationPortal
    }

    /// <summary>
    /// Универсальный интерактивный объект на карте (сундук, костёр, записка, алтарь, босс, портал).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class OverworldInteractable : MonoBehaviour
    {
        public InteractableKind kind;
        public string uniqueId;

        [Header("Сундук / Награда")]
        public string rewardItemId = "crimson_flask";
        public int rewardCount = 1;
        public Sprite openedSprite;

        [Header("Записка / Текст")]
        [TextArea(2, 5)]
        public string loreMessage;

        [Header("Босс")]
        public int bossLocationIndex = 1;
        public string bossEnemyId = "boss_1";

        [Header("Портал перехода")]
        public int requiredBossDefeated = 1;
        public int targetLocationIndex = 2;
        public string targetSceneName = "Loc2_FleshCatacombs";
        public Vector3 targetSpawnPos = new Vector3(-6f, 0f, 0f);
        public Sprite activePortalSprite;

        [Header("Эффект")]
        public ParticleSystem interactParticles;

        private SpriteRenderer sr;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            var col = GetComponent<Collider2D>();
            col.isTrigger = true;
        }

        void Start()
        {
            RefreshVisualState();
        }

        public void RefreshVisualState()
        {
            var session = GameSession.EnsureExists();

            if (kind == InteractableKind.Chest && session.openedChests.Contains(uniqueId))
            {
                if (sr != null && openedSprite != null) sr.sprite = openedSprite;
            }
            else if (kind == InteractableKind.BossEncounter && session.defeatedBosses.Contains(bossLocationIndex))
            {
                gameObject.SetActive(false);
            }
            else if (kind == InteractableKind.LocationPortal)
            {
                bool unlocked = requiredBossDefeated <= 0 || session.defeatedBosses.Contains(requiredBossDefeated);
                if (unlocked && sr != null && activePortalSprite != null)
                {
                    sr.sprite = activePortalSprite;
                }
            }
            else if (kind == InteractableKind.RelicShrine && session.defeatedElites.Contains("relic_guardian"))
            {
                // Хранитель уже повержен и клинок забран
                if (sr != null) sr.color = new Color(0.5f, 0.5f, 0.6f, 0.7f);
            }
        }

        public string GetPromptText()
        {
            var session = GameSession.EnsureExists();
            switch (kind)
            {
                case InteractableKind.Chest:
                    return session.openedChests.Contains(uniqueId) ? "" : "[E / Пробел] Открыть сундук";
                case InteractableKind.Bonfire:
                    return "[E / Пробел] Отдохнуть у костра (Лечение + Чекпоинт)";
                case InteractableKind.LoreNote:
                    return "[E / Пробел] Прочесть надпись";
                case InteractableKind.RelicShrine:
                    return session.defeatedElites.Contains("relic_guardian")
                        ? "[E / Пробел] Алтарь пуст"
                        : "[E / Пробел] Взять Освящённый серебряный клинок";
                case InteractableKind.BossEncounter:
                    return "[E / Пробел] Бросить вызов Владыке локации";
                case InteractableKind.LocationPortal:
                    bool unlocked = requiredBossDefeated <= 0 || session.defeatedBosses.Contains(requiredBossDefeated);
                    return unlocked
                        ? "[E / Пробел] Войти во врата следующей локации"
                        : "Врата запечатаны: победите босса локации!";
                default:
                    return "";
            }
        }

        public void Interact(PlayerOverworldController player)
        {
            var session = GameSession.EnsureExists();
            var hud = OverworldHUDController.Instance;

            switch (kind)
            {
                case InteractableKind.Chest:
                    if (session.openedChests.Contains(uniqueId)) return;
                    session.openedChests.Add(uniqueId);
                    session.AddItem(rewardItemId, rewardCount);
                    if (Data.GameDatabase.Items.TryGetValue(rewardItemId, out var item))
                    {
                        if (item.kind == Data.ItemKind.Weapon || item.kind == Data.ItemKind.Armor)
                        {
                            session.EquipItem(rewardItemId);
                            hud?.ShowMessage($"Получено и экипировано: <b>{item.displayName}</b>!\n{item.description}");
                        }
                        else
                        {
                            hud?.ShowMessage($"В сундуке найдено: <b>{item.displayName}</b> x{rewardCount}.\n{item.description}");
                        }
                    }
                    if (sr != null && openedSprite != null) sr.sprite = openedSprite;
                    interactParticles?.Play();
                    AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxChest);
                    player.SetInteractable(this);
                    break;

                case InteractableKind.Bonfire:
                    session.RestAtBonfire(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, player.transform.position);
                    interactParticles?.Play();
                    AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxHeal);
                    hud?.ShowMessage("Пламя костра согревает вас.\nЗдоровье и Рассудок полностью восстановлены. Точка возрождения сохранена!");
                    break;

                case InteractableKind.LoreNote:
                    hud?.ShowMessage(loreMessage);
                    break;

                case InteractableKind.RelicShrine:
                    if (session.defeatedElites.Contains("relic_guardian"))
                    {
                        hud?.ShowMessage("Освящённый серебряный клинок уже у вас.");
                        return;
                    }
                    if (ATBBattleManager.Instance != null)
                    {
                        player.SetControlsLocked(true);
                        AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxEncounter);
                        var hudRef = hud;
                        System.Action launchRelicFight = () => ATBBattleManager.Instance.StartFixedBattle("relic_guardian", false, () =>
                        {
                            player.SetControlsLocked(false);
                            if (session.hp > 0)
                            {
                                session.defeatedElites.Add("relic_guardian");
                                session.AddItem("silver_blade", 1);
                                session.EquipItem("silver_blade");
                                AudioManager.Instance?.PlayEquip();
                                RefreshVisualState();
                                hudRef?.ShowMessage("Хранитель повержен!\nВы обрели <b>Освящённый серебряный клинок</b> (+25 АТК) — оружие, способное убить Бессмертного Епископа!");
                            }
                        });
                        if (hudRef != null) hudRef.PlayBattleTransition(launchRelicFight);
                        else launchRelicFight();
                    }
                    break;

                case InteractableKind.BossEncounter:
                    if (ATBBattleManager.Instance != null)
                    {
                        player.SetControlsLocked(true);
                        AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxEncounter);
                        var hudRef = hud;
                        System.Action launchBossFight = () => ATBBattleManager.Instance.StartFixedBattle(bossEnemyId, true, () =>
                        {
                            player.SetControlsLocked(false);
                            if (session.hp > 0)
                            {
                                session.defeatedBosses.Add(bossLocationIndex);
                                RefreshAllInteractablesInScene();
                                player.ClearInteractable(this);
                                if (bossLocationIndex == 4)
                                {
                                    session.gameFinished = true;
                                    hudRef?.ShowVictoryScreen();
                                }
                                else
                                {
                                    hudRef?.ShowMessage("Владыка локации пал! Врата в следующую область теперь открыты.");
                                }
                            }
                        });
                        if (hudRef != null) hudRef.PlayBattleTransition(launchBossFight);
                        else launchBossFight();
                    }
                    break;

                case InteractableKind.LocationPortal:
                    bool unlocked = requiredBossDefeated <= 0 || session.defeatedBosses.Contains(requiredBossDefeated);
                    if (!unlocked)
                    {
                        hud?.ShowMessage("Тёмная печать не пускает вас дальше. Сначала сразите босса этой локации.");
                        return;
                    }
                    session.TransitionToLocation(targetLocationIndex, targetSceneName, targetSpawnPos);
                    break;
            }
        }

        private void RefreshAllInteractablesInScene()
        {
            var all = FindObjectsOfType<OverworldInteractable>();
            foreach (var obj in all)
            {
                obj.RefreshVisualState();
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponent<PlayerOverworldController>();
            if (player != null)
            {
                player.SetInteractable(this);
            }
        }

        void OnTriggerExit2D(Collider2D other)
        {
            var player = other.GetComponent<PlayerOverworldController>();
            if (player != null)
            {
                player.ClearInteractable(this);
            }
        }
    }
}
