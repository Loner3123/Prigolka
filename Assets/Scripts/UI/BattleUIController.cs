using System;
using System.Collections;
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
    /// Интерфейс пошагово-временного (ATB) боя от 1-го лица (стиль Black Souls 2 / OMORI):
    /// - Враги стоят прямо на фоне локации без серых рамок
    /// - Поддержка горячих клавиш (1..5, A/D для выбора цели, Space) и мыши
    /// - Вспышка урона по врагу, тряска арены, всплывающие цифры урона и виньетка боли
    /// </summary>
    public class BattleUIController : MonoBehaviour
    {
        public static BattleUIController Instance { get; private set; }

        [Header("Корневые панели")]
        public GameObject battleRoot;
        public Image battleBackgroundImage;
        public Image damageFlashOverlay;

        [Header("Отображение врагов и Босса 2")]
        public Transform enemyCardContainer;
        public GameObject enemyCardPrefab;
        public GameObject boss2CompositeContainer;
        public Image boss2LegsImg;
        public Image boss2TorsoImg;
        public Image boss2LeftArmImg;
        public Image boss2RightArmImg;
        public Animator enemyArenaAnimator;
        public Transform floatingTextLayer;
        public TMP_FontAsset uiFont;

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

        void Update()
        {
            if (battleRoot == null || !battleRoot.activeSelf) return;

            if (victoryBanner != null && victoryBanner.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E))
                {
                    OnVictoryContinueClicked();
                }
                return;
            }

            var mgr = ATBBattleManager.Instance;
            if (mgr == null || !mgr.InBattle) return;

            if (submenuPanel != null && submenuPanel.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace))
                {
                    CloseSubmenu();
                    return;
                }
                for (int k = 0; k < 9 && k < spawnedSubButtons.Count; k++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1 + k))
                    {
                        var b = spawnedSubButtons[k]?.GetComponent<Button>();
                        if (b != null && b.interactable) b.onClick.Invoke();
                        return;
                    }
                }
                return;
            }

            // Лёгкое «дыхание» живых врагов и Босса 2 на арене
            for (int i = 0; i < spawnedEnemyCards.Count && i < mgr.enemies.Count; i++)
            {
                var enemy = mgr.enemies[i];
                var spTr = spawnedEnemyCards[i]?.transform.Find("EnemySprite");
                if (spTr != null && spTr.gameObject.activeSelf)
                {
                    float bob = enemy.IsAlive ? Mathf.Sin(Time.time * 2.3f + i * 1.45f) * 0.025f : 0f;
                    spTr.localScale = new Vector3(1f - bob * 0.4f, 1f + bob, 1f);
                }
            }
            if (boss2CompositeContainer != null && boss2CompositeContainer.activeSelf)
            {
                float b2 = Mathf.Sin(Time.time * 1.9f) * 0.02f;
                boss2CompositeContainer.transform.localScale = new Vector3(1f - b2 * 0.4f, 1f + b2, 1f);
            }

            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
                mgr.CycleTarget(-1);
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
                mgr.CycleTarget(1);

            if (mgr.playerReady && !mgr.WaitModePaused)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                    OnAttackClicked();
                else if (Input.GetKeyDown(KeyCode.Alpha2))
                    OnSkillsClicked();
                else if (Input.GetKeyDown(KeyCode.Alpha3))
                    OnItemsClicked();
                else if (Input.GetKeyDown(KeyCode.Alpha4))
                    OnGuardClicked();
                else if (Input.GetKeyDown(KeyCode.Alpha5))
                    OnFleeClicked();
            }
        }

        public void OpenBattle(int locationIndex, List<BattleActor> enemies, string introText)
        {
            if (battleRoot != null) battleRoot.SetActive(true);
            if (submenuPanel != null) submenuPanel.SetActive(false);
            if (victoryBanner != null) victoryBanner.SetActive(false);
            if (damageFlashOverlay != null) damageFlashOverlay.color = new Color(0.8f, 0f, 0f, 0f);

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
                string wName = GameDatabase.Items.TryGetValue(s.equippedWeaponId, out var w) ? w.displayName : "";
                heroStatusText.text = $"{emo}{bleed}{guard}  |  <color=#ddcc88>{wName}</color>";
            }

            SetButtonsInteractable(mgr.playerReady && !mgr.WaitModePaused && (victoryBanner == null || !victoryBanner.activeSelf));

            for (int i = 0; i < spawnedEnemyCards.Count && i < mgr.enemies.Count; i++)
            {
                var card = spawnedEnemyCards[i];
                var enemy = mgr.enemies[i];
                var atbImg = card.transform.Find("AtbBarBg/AtbFill")?.GetComponent<Image>();
                if (atbImg != null)
                {
                    float g = enemy.IsAlive ? enemy.atbGauge : 0f;
                    atbImg.fillAmount = g;
                    atbImg.color = (g > 0.78f || enemy.isChargingUltimate)
                        ? Color.Lerp(new Color(0.95f, 0.45f, 0.15f, 1f), new Color(1f, 0.18f, 0.25f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 9f))
                        : new Color(0.88f, 0.72f, 0.22f, 1f);
                }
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
                arenaRt.anchoredPosition = new Vector2(0f, isBoss2 ? -2f : 120f);
            }

            for (int i = 0; i < mgr.enemies.Count; i++)
            {
                var enemy = mgr.enemies[i];
                GameObject card = Instantiate(enemyCardPrefab, enemyCardContainer);
                card.SetActive(true);
                spawnedEnemyCards.Add(card);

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
                        spriteImg.color = enemy.IsAlive ? Color.white : new Color(0.25f, 0.25f, 0.25f, 0.25f);
                    }
                }

                var nameTxt = card.transform.Find("NameText")?.GetComponent<TextMeshProUGUI>();
                if (nameTxt != null)
                {
                    bool selected = (i == mgr.selectedTargetIndex && enemy.IsAlive);
                    string prefix = selected ? "<color=#ffdd55>▶ </color>" : "";
                    string chargeTag = (enemy.IsAlive && enemy.isChargingUltimate) ? " <color=#ff3344>[ЗАРЯД!]</color>" : "";
                    string suffix = !enemy.IsAlive ? (enemy.isBodyPart ? " [ОТСЕЧЕНО]" : " [МЁРТВ]") : chargeTag;
                    nameTxt.text = prefix + enemy.displayName + suffix;
                }

                var hpFill = card.transform.Find("HpBarBg/HpFill")?.GetComponent<Image>();
                if (hpFill != null) hpFill.fillAmount = (float)enemy.hp / Mathf.Max(1, enemy.maxHp);

                var hpTxt = card.transform.Find("HpText")?.GetComponent<TextMeshProUGUI>();
                if (hpTxt != null) hpTxt.text = $"{enemy.hp}/{enemy.maxHp}";

                // Прозрачный фон карточки (враги стоят прямо на фоне локации как в Black Souls 2!)
                var bg = card.GetComponent<Image>();
                if (bg != null)
                {
                    bool selected = (i == mgr.selectedTargetIndex && enemy.IsAlive);
                    bg.color = selected
                        ? new Color(0.55f, 0.12f, 0.16f, 0.35f)
                        : new Color(0f, 0f, 0f, isBoss2 ? 0.55f : 0f);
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

        public void PlayEnemyHitEffect(BattleActor target, bool heavy, string vfxKind = "Slash")
        {
            if (enemyArenaAnimator != null)
            {
                enemyArenaAnimator.SetTrigger("Hit");
            }
            PlayEnemyVFX(target, vfxKind);
            var mgr = ATBBattleManager.Instance;
            if (mgr != null)
            {
                int idx = mgr.enemies.IndexOf(target);
                if (idx >= 0 && idx < spawnedEnemyCards.Count)
                {
                    var cardRt = spawnedEnemyCards[idx].GetComponent<RectTransform>();
                    StartCoroutine(ShakeRectRoutine(cardRt, heavy ? 16f : 8f));
                    var img = spawnedEnemyCards[idx].transform.Find("EnemySprite")?.GetComponent<Image>();
                    if (img != null && img.gameObject.activeSelf)
                    {
                        StartCoroutine(FlashImageRoutine(img, heavy ? new Color(1f, 0.88f, 0.35f) : new Color(1f, 0.32f, 0.32f)));
                    }
                }
            }
            if (boss2CompositeContainer != null && boss2CompositeContainer.activeSelf)
            {
                StartCoroutine(ShakeRectRoutine(boss2CompositeContainer.GetComponent<RectTransform>(), heavy ? 22f : 12f));
            }
        }

        public void PlayEnemyAttackTelegraph(BattleActor attacker)
        {
            var mgr = ATBBattleManager.Instance;
            if (mgr == null || attacker == null) return;
            int idx = mgr.enemies.IndexOf(attacker);
            if (idx >= 0 && idx < spawnedEnemyCards.Count)
            {
                var cardRt = spawnedEnemyCards[idx].GetComponent<RectTransform>();
                StartCoroutine(LungeRectRoutine(cardRt));
            }
            if (boss2CompositeContainer != null && boss2CompositeContainer.activeSelf)
            {
                StartCoroutine(LungeRectRoutine(boss2CompositeContainer.GetComponent<RectTransform>()));
            }
        }

        public void PlayEnemyVFX(BattleActor target, string vfxKind)
        {
            Vector2 pos = GetTargetScreenPos(target);
            StartCoroutine(PlayVFXRoutine(pos, vfxKind, 230f));
        }

        public void PlayHeroVFX(string vfxKind)
        {
            StartCoroutine(PlayVFXRoutine(new Vector2(-470f, -215f), vfxKind, 150f));
        }

        private Vector2 GetTargetScreenPos(BattleActor target)
        {
            if (boss2CompositeContainer != null && boss2CompositeContainer.activeSelf)
            {
                return boss2CompositeContainer.GetComponent<RectTransform>().anchoredPosition;
            }
            var mgr = ATBBattleManager.Instance;
            if (mgr != null && target != null)
            {
                int idx = mgr.enemies.IndexOf(target);
                if (idx >= 0 && idx < spawnedEnemyCards.Count)
                {
                    var rt = spawnedEnemyCards[idx].GetComponent<RectTransform>();
                    return new Vector2(rt.anchoredPosition.x, 125f);
                }
            }
            return new Vector2(0f, 125f);
        }

        private IEnumerator LungeRectRoutine(RectTransform rt)
        {
            if (rt == null) yield break;
            Vector2 orig = rt.anchoredPosition;
            rt.anchoredPosition = orig + new Vector2(0f, -24f);
            rt.localScale = Vector3.one * 1.12f;
            yield return new WaitForSeconds(0.16f);
            if (rt != null)
            {
                rt.anchoredPosition = orig;
                rt.localScale = Vector3.one;
            }
        }

        private IEnumerator PlayVFXRoutine(Vector2 pos, string kind, float size)
        {
            if (floatingTextLayer == null || SpriteLibrary.Instance == null) yield break;
            Sprite[] frames = SpriteLibrary.Instance.GetVfxFrames(kind);
            if (frames == null || frames.Length == 0) yield break;

            GameObject go = new GameObject("BattleVFX_" + kind, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(floatingTextLayer, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);

            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;

            foreach (var sp in frames)
            {
                if (sp == null) continue;
                img.sprite = sp;
                yield return new WaitForSeconds(0.042f);
            }
            Destroy(go);
        }

        public void PlayHeroHurtEffect()
        {
            var cam = FindObjectOfType<Overworld.CameraFollow2D>();
            cam?.TriggerShake(0.24f, 0.22f);
            PlayHeroVFX("Impact");
            if (damageFlashOverlay != null)
            {
                StartCoroutine(FadeOverlayFlash(damageFlashOverlay, new Color(0.85f, 0.04f, 0.08f, 0.50f), 0.30f));
            }
            RefreshBars();
        }

        public void SpawnFloatingText(BattleActor target, string text, Color color)
        {
            if (floatingTextLayer == null) return;
            Vector2 pos = new Vector2(0f, 150f);
            var mgr = ATBBattleManager.Instance;
            if (mgr != null && target != null)
            {
                int idx = mgr.enemies.IndexOf(target);
                if (idx >= 0 && idx < spawnedEnemyCards.Count)
                {
                    var rt = spawnedEnemyCards[idx].GetComponent<RectTransform>();
                    pos = new Vector2(rt.anchoredPosition.x + UnityEngine.Random.Range(-30f, 30f), 145f);
                }
            }
            StartCoroutine(AnimateFloatingText(pos, text, color));
        }

        public void SpawnHeroFloatingText(string text, Color color)
        {
            if (floatingTextLayer == null) return;
            StartCoroutine(AnimateFloatingText(new Vector2(-460f, -155f), text, color));
        }

        private IEnumerator AnimateFloatingText(Vector2 startPos, string text, Color color)
        {
            GameObject go = new GameObject("FloatPopup", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(floatingTextLayer, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = startPos;
            rt.sizeDelta = new Vector2(260f, 48f);

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (uiFont != null) tmp.font = uiFont;
            tmp.text = $"<b>{text}</b>";
            tmp.fontSize = 26;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;

            float elapsed = 0f;
            float dur = 0.85f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / dur;
                rt.anchoredPosition = startPos + new Vector2(0f, t * 65f);
                tmp.color = new Color(color.r, color.g, color.b, 1f - t * t);
                yield return null;
            }
            Destroy(go);
        }

        private IEnumerator FlashImageRoutine(Image img, Color flashColor)
        {
            if (img == null) yield break;
            Color orig = Color.white;
            img.color = flashColor;
            yield return new WaitForSeconds(0.12f);
            if (img != null) img.color = orig;
        }

        private IEnumerator ShakeRectRoutine(RectTransform rt, float intensity)
        {
            if (rt == null) yield break;
            Vector2 orig = rt.anchoredPosition;
            for (int i = 0; i < 6; i++)
            {
                rt.anchoredPosition = orig + UnityEngine.Random.insideUnitCircle * intensity;
                yield return new WaitForSeconds(0.03f);
            }
            rt.anchoredPosition = orig;
        }

        private IEnumerator FadeOverlayFlash(Image img, Color startColor, float dur)
        {
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float a = Mathf.Lerp(startColor.a, 0f, t / dur);
                img.color = new Color(startColor.r, startColor.g, startColor.b, a);
                yield return null;
            }
            img.color = new Color(startColor.r, startColor.g, startColor.b, 0f);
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
                CreateSubButton($"<b>{skill.displayName}</b> ({skill.mpCost} MP) — {skill.description}", () =>
                {
                    CloseSubmenu();
                    ATBBattleManager.Instance?.PlayerUseSkill(skill);
                });
            }
            CreateSubButton("<< Назад [Esc]", CloseSubmenu);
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
                bool equipped = (s.equippedWeaponId == item.id || s.equippedArmorId == item.id);
                string label = item.kind == ItemKind.Consumable
                    ? $"<b>{item.displayName}</b> x{slot.count} — {item.description}"
                    : (equipped ? $"<color=#ffdd55>[НАДЕТО]</color> {item.displayName}" : $"[Надеть бесплатно] <b>{item.displayName}</b> — {item.description}");

                string capturedId = item.id;
                CreateSubButton(label, () =>
                {
                    CloseSubmenu();
                    ATBBattleManager.Instance?.PlayerUseItem(capturedId);
                });
            }
            CreateSubButton("<< Назад [Esc]", CloseSubmenu);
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
                string lvl = leveledUp ? "\n<color=#ffdd55><b>НОВЫЙ УРОВЕНЬ! (+2 очка характеристик [Tab])</b></color>" : "";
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
