using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using AshenCrown.Core;
using AshenCrown.Data;
using AshenCrown.Overworld;
using AshenCrown.Audio;

namespace AshenCrown.UI
{
    /// <summary>
    /// Управляет игровым HUD при исследовании мира, инвентарём, прокачкой статов,
    /// диалоговыми окнами, экраном поражения и экраном финальной победы.
    /// </summary>
    public class OverworldHUDController : MonoBehaviour
    {
        public static OverworldHUDController Instance { get; private set; }

        [Header("HUD Панель")]
        public TextMeshProUGUI locationTitleText;
        public TextMeshProUGUI statsSummaryText;
        public Image hpFill;
        public TextMeshProUGUI hpText;
        public Image mpFill;
        public TextMeshProUGUI mpText;
        public Image dangerFill;
        public TextMeshProUGUI promptText;

        [Header("Окно сообщений")]
        public GameObject messagePanel;
        public TextMeshProUGUI messageText;

        [Header("Меню персонажа / инвентаря")]
        public GameObject characterPanel;
        public TextMeshProUGUI charDetailsText;
        public TextMeshProUGUI statPointsText;
        public GameObject statButtonsGroup;
        public Transform inventoryContainer;
        public GameObject inventoryButtonPrefab;

        [Header("Экран Поражения и Победы")]
        public GameObject gameOverPanel;
        public TextMeshProUGUI gameOverStatsText;
        public GameObject victoryPanel;
        public TextMeshProUGUI victoryStatsText;

        private PlayerOverworldController player;
        private readonly List<GameObject> spawnedItemButtons = new List<GameObject>();

        public bool IsModalOpen =>
            (messagePanel != null && messagePanel.activeSelf) ||
            (characterPanel != null && characterPanel.activeSelf) ||
            (gameOverPanel != null && gameOverPanel.activeSelf) ||
            (victoryPanel != null && victoryPanel.activeSelf);

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            player = FindObjectOfType<PlayerOverworldController>();
            CloseAllModals();
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            RefreshHUD();
        }

        void Update()
        {
            RefreshHUD();
        }

        public void RefreshHUD()
        {
            var s = GameSession.EnsureExists();
            if (hpFill != null) hpFill.fillAmount = (float)s.hp / Mathf.Max(1, s.maxHp);
            if (hpText != null) hpText.text = $"HP: {s.hp}/{s.maxHp}";
            if (mpFill != null) mpFill.fillAmount = (float)s.mp / Mathf.Max(1, s.maxMp);
            if (mpText != null) mpText.text = $"MP: {s.mp}/{s.maxMp}";

            if (statsSummaryText != null)
            {
                string pts = s.statPoints > 0 ? $"  <color=#ffdd55>[+{s.statPoints} ОЧК!]</color>" : "";
                statsSummaryText.text = $"Ур.{s.level} | АТК {s.TotalAtk} | ЗАЩ {s.TotalDef} | ЛВК {s.TotalAgi}{pts}";
            }

            if (dangerFill != null && player != null)
            {
                dangerFill.fillAmount = player.encounterGauge / 100f;
            }
        }

        public void SetPrompt(string text)
        {
            if (promptText != null)
            {
                promptText.text = text;
                promptText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            }
        }

        public void ShowMessage(string msg)
        {
            if (messagePanel == null || messageText == null) return;
            messagePanel.SetActive(true);
            messageText.text = msg;
        }

        public void CloseAllModals()
        {
            if (messagePanel != null) messagePanel.SetActive(false);
            if (characterPanel != null) characterPanel.SetActive(false);
        }

        public void ToggleCharacterMenu()
        {
            if (characterPanel == null) return;
            bool next = !characterPanel.activeSelf;
            characterPanel.SetActive(next);
            if (next) RefreshCharacterMenu();
        }

        public void RefreshCharacterMenu()
        {
            var s = GameSession.EnsureExists();
            string wName = GameDatabase.Items.TryGetValue(s.equippedWeaponId, out var w) ? w.displayName : "-";
            string aName = GameDatabase.Items.TryGetValue(s.equippedArmorId, out var a) ? a.displayName : "-";

            if (charDetailsText != null)
            {
                charDetailsText.text =
                    $"<b>Уровень {s.level}</b> (Опыт: {s.xp}/{s.xpToNext})\n" +
                    $"HP: {s.hp}/{s.maxHp}   |   MP: {s.mp}/{s.maxMp}\n" +
                    $"Атака: {s.TotalAtk}   |   Защита: {s.TotalDef}   |   Ловкость: {s.TotalAgi}\n" +
                    $"Оружие: <color=#ffdd88>{wName}</color>\n" +
                    $"Броня: <color=#88ccff>{aName}</color>";
            }

            if (statPointsText != null)
            {
                statPointsText.text = s.statPoints > 0
                    ? $"Доступно очков характеристик: <color=#ffdd55><b>{s.statPoints}</b></color>"
                    : "Свободных очков нет (побеждайте врагов для роста уровня).";
            }

            if (statButtonsGroup != null)
            {
                statButtonsGroup.SetActive(s.statPoints > 0);
            }

            foreach (var b in spawnedItemButtons) Destroy(b);
            spawnedItemButtons.Clear();

            if (inventoryContainer != null && inventoryButtonPrefab != null)
            {
                foreach (var slot in s.inventory)
                {
                    if (!GameDatabase.Items.TryGetValue(slot.itemId, out var item)) continue;
                    GameObject btnObj = Instantiate(inventoryButtonPrefab, inventoryContainer);
                    btnObj.SetActive(true);
                    spawnedItemButtons.Add(btnObj);

                    var txt = btnObj.GetComponentInChildren<TextMeshProUGUI>();
                    bool isEquipped = s.equippedWeaponId == item.id || s.equippedArmorId == item.id;
                    if (txt != null)
                    {
                        if (item.kind == ItemKind.Consumable)
                            txt.text = $"{item.displayName} x{slot.count} — Использовать";
                        else
                            txt.text = isEquipped ? $"[НАДЕТО] {item.displayName}" : $"{item.displayName} — Надеть";
                    }

                    string capturedId = item.id;
                    btnObj.GetComponent<Button>().onClick.AddListener(() => OnInventoryItemClicked(capturedId));
                }
            }
        }

        private void OnInventoryItemClicked(string itemId)
        {
            var s = GameSession.EnsureExists();
            if (!GameDatabase.Items.TryGetValue(itemId, out var item)) return;

            if (item.kind == ItemKind.Weapon || item.kind == ItemKind.Armor)
            {
                s.EquipItem(itemId);
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxChest);
            }
            else if (item.damage <= 0) // Лечебный расходник
            {
                if (s.ConsumeItem(itemId))
                {
                    if (item.healHp > 0) s.hp = Mathf.Min(s.maxHp, s.hp + item.healHp);
                    if (item.healMp > 0) s.mp = Mathf.Min(s.maxMp, s.mp + item.healMp);
                    AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxHeal);
                }
            }
            RefreshCharacterMenu();
            RefreshHUD();
        }

        public void OnUpgradeStat(string statName)
        {
            GameSession.EnsureExists().SpendStatPoint(statName);
            AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxLevelUp);
            RefreshCharacterMenu();
            RefreshHUD();
        }

        public void ShowGameOverScreen()
        {
            CloseAllModals();
            if (gameOverPanel == null) return;
            gameOverPanel.SetActive(true);

            var s = GameSession.EnsureExists();
            if (gameOverStatsText != null)
            {
                int mins = Mathf.FloorToInt(s.playTimeSeconds / 60f);
                int secs = Mathf.FloorToInt(s.playTimeSeconds % 60f);
                gameOverStatsText.text = $"Уровень: {s.level} | Побед: {s.battlesWon} | Время: {mins:00}:{secs:00}";
            }
        }

        public void ShowVictoryScreen()
        {
            CloseAllModals();
            if (victoryPanel == null) return;
            victoryPanel.SetActive(true);
            AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxVictory);

            var s = GameSession.EnsureExists();
            if (victoryStatsText != null)
            {
                int mins = Mathf.FloorToInt(s.playTimeSeconds / 60f);
                int secs = Mathf.FloorToInt(s.playTimeSeconds % 60f);
                victoryStatsText.text =
                    $"Вы сокрушили Короля Пепла и освободили проклятые земли!\n\n" +
                    $"Итоговый уровень: {s.level}\n" +
                    $"Выиграно боёв: {s.battlesWon}\n" +
                    $"Время прохождения: {mins:00}:{secs:00}";
            }
        }

        public void OnRespawnAtBonfire()
        {
            GameSession.EnsureExists().RespawnAtCheckpoint();
        }

        public void OnRestartFullGame()
        {
            var s = GameSession.EnsureExists();
            s.ResetNewGame();
            SceneManager.LoadScene("Loc1_AshenWoods");
        }

        public void OnReturnToMainMenu()
        {
            SceneManager.LoadScene("MainMenu");
        }
    }
}
