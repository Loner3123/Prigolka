using System.Collections;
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
    /// Управляет игровым HUD при исследовании мира, трекером целей, инвентарём,
    /// прокачкой статов, диалоговыми окнами, плавным затемнением и экранами исхода.
    /// </summary>
    public class OverworldHUDController : MonoBehaviour
    {
        public static OverworldHUDController Instance { get; private set; }

        [Header("HUD Панель")]
        public TextMeshProUGUI locationTitleText;
        public TextMeshProUGUI objectiveText;
        public TextMeshProUGUI statsSummaryText;
        public Image hpFill;
        public TextMeshProUGUI hpText;
        public Image mpFill;
        public TextMeshProUGUI mpText;
        public Image dangerFill;
        public TextMeshProUGUI promptText;
        public Image fadeOverlay;
        public Image battleTransitionOverlay;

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
            if (battleTransitionOverlay != null) battleTransitionOverlay.gameObject.SetActive(false);
            if (fadeOverlay != null) StartCoroutine(FadeInRoutine());
            RefreshHUD();
        }

        public void PlayBattleTransition(System.Action onMidTransition)
        {
            StartCoroutine(BattleTransitionRoutine(onMidTransition));
        }

        private IEnumerator BattleTransitionRoutine(System.Action onMidTransition)
        {
            var cam = FindObjectOfType<CameraFollow2D>();
            cam?.TriggerShake(0.28f, 0.24f);

            if (battleTransitionOverlay != null)
            {
                battleTransitionOverlay.gameObject.SetActive(true);
                var rt = battleTransitionOverlay.GetComponent<RectTransform>();
                float t = 0f;
                float dur = 0.28f;
                while (t < dur)
                {
                    t += Time.unscaledDeltaTime;
                    float p = t / dur;
                    battleTransitionOverlay.color = new Color(0.95f, 0.9f, 0.92f, Mathf.Sin(p * Mathf.PI) * 0.85f);
                    if (rt != null) rt.localScale = Vector3.one * (1f + p * 0.35f);
                    yield return null;
                }
                if (rt != null) rt.localScale = Vector3.one;
                battleTransitionOverlay.gameObject.SetActive(false);
            }
            else
            {
                yield return new WaitForSeconds(0.18f);
            }

            onMidTransition?.Invoke();
        }

        private IEnumerator FadeInRoutine()
        {
            fadeOverlay.gameObject.SetActive(true);
            float t = 0f;
            float dur = 0.55f;
            while (t < dur)
            {
                t += Time.deltaTime;
                fadeOverlay.color = new Color(0f, 0f, 0f, 1f - (t / dur));
                yield return null;
            }
            fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            fadeOverlay.gameObject.SetActive(false);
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

            if (objectiveText != null)
            {
                objectiveText.text = GetCurrentObjectiveText(s);
            }

            if (dangerFill != null && player != null)
            {
                float ratio = player.encounterGauge / 100f;
                dangerFill.fillAmount = ratio;
                dangerFill.color = ratio > 0.72f
                    ? Color.Lerp(new Color(0.85f, 0.25f, 0.25f, 1f), new Color(1f, 0.1f, 0.18f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 10f))
                    : Color.Lerp(new Color(0.55f, 0.35f, 0.78f, 1f), new Color(0.92f, 0.45f, 0.22f, 1f), ratio);
            }
        }

        private string GetCurrentObjectiveText(GameSession s)
        {
            int loc = s.currentLocationIndex;
            if (s.defeatedBosses.Contains(loc))
            {
                return loc == 4 ? "<color=#ffdd55>Цель выполнена!</color>" : "<color=#88ff88>Цель: Войти во врата на востоке</color>";
            }
            switch (loc)
            {
                case 1: return "<color=#ddcc88>Цель: Победить Мать Воронов (Восток)</color>";
                case 2: return "<color=#ddcc88>Цель: Победить Палача (Отсекайте части тела)</color>";
                case 3:
                    return s.defeatedElites.Contains("relic_guardian")
                        ? "<color=#88ccff>Цель: Сразить Епископа (Серебряный клинок)</color>"
                        : "<color=#ddcc88>Цель: Найти Серебряный клинок (Юг Собора)</color>";
                default: return "<color=#ff8888>Цель: Свергнуть Короля Пепла (3 фазы)</color>";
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
            AudioManager.Instance?.PlayMenuCursor();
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
                            txt.text = $"{item.displayName} x{slot.count} — {item.description}";
                        else
                            txt.text = isEquipped ? $"<color=#ffdd55>[НАДЕТО]</color> {item.displayName}" : $"{item.displayName} — Надеть";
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
                AudioManager.Instance?.PlayEquip();
            }
            else if (item.damage <= 0)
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
            AudioManager.Instance?.PlayMenuConfirm();
            GameSession.EnsureExists().RespawnAtCheckpoint();
        }

        public void OnRestartFullGame()
        {
            AudioManager.Instance?.PlayMenuConfirm();
            var s = GameSession.EnsureExists();
            s.ResetNewGame();
            SceneManager.LoadScene("Loc1_AshenWoods");
        }

        public void OnReturnToMainMenu()
        {
            AudioManager.Instance?.PlayMenuCursor();
            SceneManager.LoadScene("MainMenu");
        }
    }
}
