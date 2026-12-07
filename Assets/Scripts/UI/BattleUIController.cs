using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using AshenCrown.Audio;
using AshenCrown.Battle;
using AshenCrown.Core;
using AshenCrown.Data;

namespace AshenCrown.UI
{
    /// <summary>
    /// Интерфейс пошагово-временного (ATB) боя от 1-го лица с поддержкой:
    /// - Портрета героя (как в OMORI / Black Souls)
    /// - Модульного босса с отсечением конечностей (Fear & Hunger)
    /// - Шкал ATB, подменю навыков/предметов, частиц удара и аниматора
    /// </summary>
    public class BattleUIController : MonoBehaviour
    {
        public static BattleUIController Instance { get; private set; }

        [Header("Корневые панели")]
        public GameObject battleRoot;
        public Image battleBackgroundImage;

        [Header("Отображение врагов и Босса 2")]
        public Transform enemyCardContainer;
        public GameObject enemyCardPrefab;
        public GameObject boss2CompositeContainer;
        public Image boss2LegsImg;
        public Image boss2TorsoImg;
        public Image boss2LeftArmImg;
        public Image boss2RightArmImg;
        public Animator enemyArenaAnimator;
        public ParticleSystem hitParticles;

        [Header("HUD Игрока в бою")]
        public Image heroPortraitImage;
        public Image heroHpFill;
        public TextMeshProUGUI heroHpText;
        public Image heroMpFill;
        public TextMeshProUGUI heroMpText;
        public Image heroAtbFill;
        public TextMeshProUGUI heroStatusText;

        [Header("Кнопки действий")]
        public Button attackBtn;
        public Button skillsBtn;
        public Button itemsBtn;
        public Button guardBtn;
        public Button fleeBtn;

        [Header("Подменю (Навыки / Предметы)")]
        public GameObject submenuPanel;
        public Transform submenuContainer;
        public GameObject submenuButtonPrefab;

        [Header("Боевой лог и Победа")]
        public TextMeshProUGUI battleLogText;
        public GameObject victoryBanner;
        public TextMeshProUGUI victoryText;
        public Button victoryContinueBtn;

        private readonly List<string> logLines = new List<string>();
        private readonly List<GameObject> spawnedEnemyCards = new List<GameObject>();
        private readonly List<GameObject> spawnedSubButtons = new List<GameObject>();
        private Action onVictoryContinue;

        void Awake()
        {
            Instance = this;
            if (battleRoot != null) battleRoot.SetActive(false);
        }

        public void OpenBattle(int locationIndex, List<BattleActor> enemies, string introText)
        {
            if (battleRoot != null) battleRoot.SetActive(true);
            if (submenuPanel != null) submenuPanel.SetActive(false);
            if (victoryBanner != null) victoryBanner.SetActive(false);

            if (battleBackgroundImage != null && SpriteLibrary.Instance != null)
            {
                battleBackgroundImage.sprite = SpriteLibrary.Instance.GetBattleBackground(locationIndex);
            }

            logLines.Clear();
            LogMessage(introText);
            RefreshEnemies();
            RefreshBars();
            SetButtonsInteractable(false);
        }

        public void CloseBattle()
        {
            if (battleRoot != null) battleRoot.SetActive(false);
        }

        public void OnPlayerTurnReady()
        {
            SetButtonsInteractable(true);
            RefreshBars();
        }

        private void SetButtonsInteractable(bool active)
        {
            if (attackBtn != null) attackBtn.interactable = active;
            if (skillsBtn != null) skillsBtn.interactable = active;
            if (itemsBtn != null) itemsBtn.interactable = active;
            if (guardBtn != null) guardBtn.interactable = active;
            if (fleeBtn != null) fleeBtn.interactable = active && (ATBBattleManager.Instance == null || !ATBBattleManager.Instance.IsBossBattle);
        }

        public void RefreshBars()
        {
            var mgr = ATBBattleManager.Instance;
            var s = GameSession.EnsureExists();
            if (mgr == null) return;

            if (heroHpFill != null) heroHpFill.fillAmount = (float)s.hp / Mathf.Max(1, s.maxHp);
            if (heroHpText != null) heroHpText.text = $"HP {s.hp}/{s.maxHp}";
            if (heroMpFill != null) heroMpFill.fillAmount = (float)s.mp / Mathf.Max(1, s.maxMp);
            if (heroMpText != null) heroMpText.text = $"MP {s.mp}/{s.maxMp}";
            if (heroAtbFill != null) heroAtbFill.fillAmount = mgr.playerAtb;

            if (heroPortraitImage != null && SpriteLibrary.Instance != null)
            {
                bool lowHp = s.hp < s.maxHp * 0.35f || mgr.playerBleedTurns > 0;
                heroPortraitImage.sprite = lowHp
                    ? SpriteLibrary.Instance.heroPortraitHurt
                    : SpriteLibrary.Instance.heroPortraitNormal;
            }

            if (heroStatusText != null)
            {
                string emo = TranslateEmotion(mgr.playerEmotion);
                string bleed = mgr.playerBleedTurns > 0 ? " <color=#ff4444>[КРОВОТОК]</color>" : "";
                string guard = mgr.isGuarding ? " <color=#88ccff>[ЩИТ]</color>" : "";
                heroStatusText.text = $"Состояние: {emo}{bleed}{guard}";
            }

            SetButtonsInteractable(mgr.playerReady && !mgr.WaitModePaused && (victoryBanner == null || !victoryBanner.activeSelf));

            // Обновляем ATB-полосы на карточках врагов
            for (int i = 0; i < spawnedEnemyCards.Count && i < mgr.enemies.Count; i++)
            {
                var card = spawnedEnemyCards[i];
                var enemy = mgr.enemies[i];
                var atbImg = card.transform.Find("AtbBarBg/AtbFill")?.GetComponent<Image>();
                if (atbImg != null) atbImg.fillAmount = enemy.IsAlive ? enemy.atbGauge : 0f;
            }
        }

        public void RefreshEnemies()
        {
            var mgr = ATBBattleManager.Instance;
            if (mgr == null) return;

            foreach (var c in spawnedEnemyCards) Destroy(c);
            spawnedEnemyCards.Clear();

            bool isBoss2 = mgr.enemies.Exists(e => e.isBodyPart);
            if (boss2CompositeContainer != null)
            {
                boss2CompositeContainer.SetActive(isBoss2);
                if (isBoss2) UpdateBoss2CompositeSprites(mgr.enemies);
            }

            if (enemyCardContainer == null || enemyCardPrefab == null) return;
            var arenaRt = enemyCardContainer.GetComponent<RectTransform>();
            if (arenaRt != null)
            {
                arenaRt.anchoredPosition = new Vector2(0f, isBoss2 ? 36f : 135f);
            }

            for (int i = 0; i < mgr.enemies.Count; i++)
            {
                var enemy = mgr.enemies[i];
                GameObject card = Instantiate(enemyCardPrefab, enemyCardContainer);
                card.SetActive(true);
                spawnedEnemyCards.Add(card);

                // Если это Босс 2, большой спрайт рисуется композитно по центру, а на карточках оставляем компактные кнопки таргета
                var spriteImg = card.transform.Find("EnemySprite")?.GetComponent<Image>();
                if (spriteImg != null)
                {
                    if (isBoss2)
                    {
                        spriteImg.gameObject.SetActive(false);
                    }
                    else
                    {
                        spriteImg.gameObject.SetActive(true);
                        spriteImg.sprite = SpriteLibrary.Instance?.GetSprite(enemy.spritePath);
                        spriteImg.color = enemy.IsAlive ? Color.white : new Color(0.3f, 0.3f, 0.3f, 0.35f);
                    }
                }

                var nameTxt = card.transform.Find("NameText")?.GetComponent<TextMeshProUGUI>();
                if (nameTxt != null)
                {
                    bool selected = (i == mgr.selectedTargetIndex && enemy.IsAlive);
                    string prefix = selected ? "<color=#ffdd55>> </color>" : "";
                    string suffix = !enemy.IsAlive ? (enemy.isBodyPart ? " [ОТСЕЧЕНО]" : " [МЁРТВ]") : "";
                    nameTxt.text = prefix + enemy.displayName + suffix;
                }

                var hpFill = card.transform.Find("HpBarBg/HpFill")?.GetComponent<Image>();
                if (hpFill != null) hpFill.fillAmount = (float)enemy.hp / Mathf.Max(1, enemy.maxHp);

                var hpTxt = card.transform.Find("HpText")?.GetComponent<TextMeshProUGUI>();
                if (hpTxt != null) hpTxt.text = $"{enemy.hp}/{enemy.maxHp}";

                var bg = card.GetComponent<Image>();
                if (bg != null)
                {
                    bg.color = (i == mgr.selectedTargetIndex && enemy.IsAlive)
                        ? new Color(0.35f, 0.14f, 0.18f, 0.95f)
                        : new Color(0.10f, 0.09f, 0.13f, 0.88f);
                }

                int capturedIdx = i;
                var btn = card.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.AddListener(() =>
                    {
                        AudioManager.Instance?.PlayMenuCursor();
                        mgr.SelectTarget(capturedIdx);
                    });
                }
            }
        }

        private void UpdateBoss2CompositeSprites(List<BattleActor> parts)
        {
            foreach (var p in parts)
            {
                bool alive = p.IsAlive;
                if (p.bodyPartId == "legs" && boss2LegsImg != null) boss2LegsImg.enabled = alive;
                if (p.bodyPartId == "torso" && boss2TorsoImg != null) boss2TorsoImg.enabled = alive;
                if (p.bodyPartId == "left_arm" && boss2LeftArmImg != null) boss2LeftArmImg.enabled = alive;
                if (p.bodyPartId == "right_arm" && boss2RightArmImg != null) boss2RightArmImg.enabled = alive;
            }
        }

        public void PlayEnemyHitEffect(BattleActor target, bool heavy)
        {
            if (enemyArenaAnimator != null)
            {
                enemyArenaAnimator.SetTrigger("Hit");
            }
            if (hitParticles != null)
            {
                var main = hitParticles.main;
                main.startColor = heavy ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(0.9f, 0.15f, 0.2f, 1f);
                hitParticles.Emit(heavy ? 28 : 16);
            }
        }

        public void PlayHeroHurtEffect()
        {
            var cam = FindObjectOfType<Overworld.CameraFollow2D>();
            cam?.TriggerShake(0.22f, 0.2f);
            RefreshBars();
        }

        public void LogMessage(string msg)
        {
            logLines.Add(msg);
            if (logLines.Count > 4) logLines.RemoveAt(0);
            if (battleLogText != null)
            {
                battleLogText.text = string.Join("\n", logLines);
            }
        }

        // =====================================================================
        // КНОПКИ МЕНЮ ДЕЙСТВИЙ
        // =====================================================================
        public void OnAttackClicked()
        {
            CloseSubmenu();
            ATBBattleManager.Instance?.PlayerBasicAttack();
        }

        public void OnGuardClicked()
        {
            CloseSubmenu();
            ATBBattleManager.Instance?.PlayerGuard();
        }

        public void OnFleeClicked()
        {
            CloseSubmenu();
            ATBBattleManager.Instance?.PlayerAttemptFlee();
        }

        public void OnSkillsClicked()
        {
            AudioManager.Instance?.PlayMenuCursor();
            if (submenuPanel == null) return;
            if (submenuPanel.activeSelf) { CloseSubmenu(); return; }

            submenuPanel.SetActive(true);
            if (ATBBattleManager.Instance != null) ATBBattleManager.Instance.WaitModePaused = true;

            ClearSubButtons();
            foreach (var skill in GameDatabase.Skills)
            {
                CreateSubButton($"{skill.displayName} ({skill.mpCost} MP) — {skill.description}", () =>
                {
                    CloseSubmenu();
                    ATBBattleManager.Instance?.PlayerUseSkill(skill);
                });
            }
            CreateSubButton("<< Назад", CloseSubmenu);
        }

        public void OnItemsClicked()
        {
            AudioManager.Instance?.PlayMenuCursor();
            if (submenuPanel == null) return;
            if (submenuPanel.activeSelf) { CloseSubmenu(); return; }

            submenuPanel.SetActive(true);
            if (ATBBattleManager.Instance != null) ATBBattleManager.Instance.WaitModePaused = true;

            ClearSubButtons();
            var s = GameSession.EnsureExists();
            foreach (var slot in s.inventory)
            {
                if (!GameDatabase.Items.TryGetValue(slot.itemId, out var item)) continue;
                string label = item.kind == ItemKind.Consumable
                    ? $"{item.displayName} x{slot.count} ({item.description})"
                    : $"[Экипировать] {item.displayName} ({item.description})";

                string capturedId = item.id;
                CreateSubButton(label, () =>
                {
                    CloseSubmenu();
                    ATBBattleManager.Instance?.PlayerUseItem(capturedId);
                });
            }
            CreateSubButton("<< Назад", CloseSubmenu);
        }

        public void CloseSubmenu()
        {
            if (submenuPanel != null) submenuPanel.SetActive(false);
            if (ATBBattleManager.Instance != null) ATBBattleManager.Instance.WaitModePaused = false;
        }

        private void ClearSubButtons()
        {
            foreach (var b in spawnedSubButtons) Destroy(b);
            spawnedSubButtons.Clear();
        }

        private void CreateSubButton(string text, UnityEngine.Events.UnityAction onClick)
        {
            if (submenuContainer == null || submenuButtonPrefab == null) return;
            GameObject obj = Instantiate(submenuButtonPrefab, submenuContainer);
            obj.SetActive(true);
            spawnedSubButtons.Add(obj);
            var tmp = obj.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.text = text;
            obj.GetComponent<Button>().onClick.AddListener(onClick);
        }

        public void ShowVictoryBanner(int xp, bool leveledUp, Action onContinue)
        {
            onVictoryContinue = onContinue;
            SetButtonsInteractable(false);
            if (victoryBanner != null) victoryBanner.SetActive(true);
            if (victoryText != null)
            {
                string lvl = leveledUp ? "\n<color=#ffdd55><b>НОВЫЙ УРОВЕНЬ! (+2 очка характеристик в меню [Tab])</b></color>" : "";
                victoryText.text = $"<b>ПОБЕДА!</b>\nПолучено опыта: +{xp} XP{lvl}";
            }
        }

        public void OnVictoryContinueClicked()
        {
            AudioManager.Instance?.PlayMenuConfirm();
            if (victoryBanner != null) victoryBanner.SetActive(false);
            CloseBattle();
            onVictoryContinue?.Invoke();
        }

        private string TranslateEmotion(EmotionState emo)
        {
            switch (emo)
            {
                case EmotionState.Fury: return "<color=#ff6644>Ярость</color>";
                case EmotionState.Fear: return "<color=#bb88ff>Страх</color>";
                case EmotionState.Despair: return "<color=#88aaff>Стойкость</color>";
                default: return "Спокойствие";
            }
        }
    }
}
