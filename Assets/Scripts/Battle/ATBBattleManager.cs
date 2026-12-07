using System;
using System.Collections.Generic;
using UnityEngine;
using AshenCrown.Data;
using AshenCrown.Core;
using AshenCrown.Audio;
using AshenCrown.UI;

namespace AshenCrown.Battle
{
    [Serializable]
    public class BattleActor
    {
        public string uid;
        public string displayName;
        public int maxHp;
        public int hp;
        public int atk;
        public int def;
        public float atbSpeed;
        public float atbGauge;
        public int xpReward;
        public bool isBoss;
        public bool isBodyPart;
        public string bodyPartId;
        public string attackName = "Удар";
        public bool appliesBleed;
        public bool slowsPlayer;
        public string spritePath;
        public BossMechanicType bossMechanic = BossMechanicType.None;
        public int bossPhase = 1;
        public int turnCounter = 0;
        public bool isChargingUltimate = false;
        public int bleedTurns = 0;

        public bool IsAlive => hp > 0;
    }

    /// <summary>
    /// Движок пошагово-временной боевой системы (ATB) с уникальными механиками 4 боссов,
    /// статус-эффектами, эмоциями (OMORI) и отсечением конечностей (Fear & Hunger).
    /// </summary>
    public class ATBBattleManager : MonoBehaviour
    {
        public static ATBBattleManager Instance { get; private set; }

        public bool InBattle { get; private set; }
        public bool WaitModePaused { get; set; }
        public bool IsBossBattle { get; private set; }

        [Header("Состояние игрока в бою")]
        public float playerAtb = 0f;
        public bool playerReady = false;
        public bool isGuarding = false;
        public int playerBleedTurns = 0;
        public EmotionState playerEmotion = EmotionState.Neutral;
        public int selectedTargetIndex = 0;

        public List<BattleActor> enemies = new List<BattleActor>();

        private Action onBattleCompleteCallback;
        private int currentLocation = 1;
        private int totalXpEarned = 0;
        private float postAttackDelay = 0f;

        void Awake()
        {
            Instance = this;
        }

        public void StartRandomEncounter(int locationIndex, Action onComplete)
        {
            currentLocation = locationIndex;
            IsBossBattle = false;
            onBattleCompleteCallback = onComplete;

            var pool = EnemyDatabase.GetEncounterPoolForLocation(locationIndex);
            int count = UnityEngine.Random.value < 0.35f ? 2 : 1;
            enemies.Clear();

            for (int i = 0; i < count; i++)
            {
                string eid = pool[UnityEngine.Random.Range(0, pool.Count)];
                AddEnemyFromTemplate(eid, count > 1 ? $" #{i + 1}" : "");
            }

            BeginBattle($"Из мрака появляется враг: {enemies[0].displayName}!");
        }

        public void StartFixedBattle(string enemyId, bool isBoss, Action onComplete)
        {
            var session = GameSession.EnsureExists();
            currentLocation = session.currentLocationIndex;
            IsBossBattle = isBoss;
            onBattleCompleteCallback = onComplete;
            enemies.Clear();

            if (!EnemyDatabase.Enemies.TryGetValue(enemyId, out var tmpl)) return;

            if (tmpl.bossMechanic == BossMechanicType.Dismemberment)
            {
                // Босс 2 состоит из 4 отдельных частей тела (Fear & Hunger)
                foreach (var part in tmpl.bodyParts)
                {
                    enemies.Add(new BattleActor
                    {
                        uid = part.partId,
                        displayName = part.partName,
                        maxHp = part.maxHp,
                        hp = part.maxHp,
                        atk = part.atk,
                        def = tmpl.def,
                        atbSpeed = part.atbSpeed,
                        atbGauge = UnityEngine.Random.Range(0.1f, 0.35f),
                        xpReward = 55,
                        isBoss = true,
                        isBodyPart = true,
                        bodyPartId = part.partId,
                        attackName = part.attackName,
                        appliesBleed = part.appliesBleed,
                        slowsPlayer = part.slowsPlayer,
                        spritePath = part.spriteResourcePath,
                        bossMechanic = BossMechanicType.Dismemberment
                    });
                }
            }
            else
            {
                AddEnemyFromTemplate(enemyId, "");
            }

            string intro = !string.IsNullOrEmpty(tmpl.loreHint)
                ? $"<b>{tmpl.displayName}</b> преграждает путь!\n<i>{tmpl.loreHint}</i>"
                : $"Начался бой: <b>{tmpl.displayName}</b>!";

            BeginBattle(intro);
        }

        private void AddEnemyFromTemplate(string enemyId, string suffix)
        {
            if (!EnemyDatabase.Enemies.TryGetValue(enemyId, out var tmpl)) return;
            enemies.Add(new BattleActor
            {
                uid = Guid.NewGuid().ToString(),
                displayName = tmpl.displayName + suffix,
                maxHp = tmpl.maxHp,
                hp = tmpl.maxHp,
                atk = tmpl.atk,
                def = tmpl.def,
                atbSpeed = tmpl.atbSpeed,
                atbGauge = UnityEngine.Random.Range(0.15f, 0.45f),
                xpReward = tmpl.xpReward,
                isBoss = tmpl.isBoss,
                spritePath = tmpl.spriteName,
                bossMechanic = tmpl.bossMechanic,
                bossPhase = 1
            });
        }

        private void BeginBattle(string introText)
        {
            InBattle = true;
            WaitModePaused = false;
            playerAtb = 0.55f;
            playerReady = false;
            isGuarding = false;
            playerBleedTurns = 0;
            playerEmotion = EmotionState.Neutral;
            selectedTargetIndex = 0;
            totalXpEarned = 0;
            postAttackDelay = 0.4f;

            if (AudioManager.Instance != null)
            {
                if (IsBossBattle) AudioManager.Instance.PlayBossMusic(currentLocation, 1);
                else AudioManager.Instance.PlayBattleMusic(currentLocation);
            }

            BattleUIController.Instance?.OpenBattle(currentLocation, enemies, introText);
        }

        void Update()
        {
            if (!InBattle) return;

            var session = GameSession.EnsureExists();
            if (session.hp <= 0) return;

            if (postAttackDelay > 0f)
            {
                postAttackDelay -= Time.deltaTime;
                return;
            }

            // В режиме ожидания (пока открыто подменю навыков/предметов или игрок уже готов) шкалы замедлены/на паузе
            if (WaitModePaused || playerReady)
            {
                BattleUIController.Instance?.RefreshBars();
                return;
            }

            // Заполнение ATB игрока (зависит от Ловкости и Эмоции)
            float agiMult = 1f + session.TotalAgi * 0.028f;
            if (playerEmotion == EmotionState.Fear) agiMult *= 1.2f;
            playerAtb += 0.46f * agiMult * Time.deltaTime;

            if (playerAtb >= 1f)
            {
                playerAtb = 1f;
                playerReady = true;
                isGuarding = false;
                TickPlayerTurnStatuses();
                if (session.hp <= 0) return;
                BattleUIController.Instance?.OnPlayerTurnReady();
                return;
            }

            // Заполнение ATB живых врагов
            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (!enemy.IsAlive) continue;

                enemy.atbGauge += enemy.atbSpeed * Time.deltaTime;
                if (enemy.atbGauge >= 1f)
                {
                    enemy.atbGauge = 0f;
                    ExecuteEnemyTurn(enemy);
                    postAttackDelay = 0.35f;
                    break;
                }
            }

            BattleUIController.Instance?.RefreshBars();
        }

        private void TickPlayerTurnStatuses()
        {
            var session = GameSession.EnsureExists();
            if (playerBleedTurns > 0)
            {
                playerBleedTurns--;
                int bleedDmg = Mathf.Max(4, Mathf.RoundToInt(session.maxHp * 0.06f));
                session.hp = Mathf.Max(0, session.hp - bleedDmg);
                BattleUIController.Instance?.LogMessage($"<color=#ff5555>Кровотечение отнимает {bleedDmg} HP!</color>");
                BattleUIController.Instance?.PlayHeroHurtEffect();
                if (session.hp <= 0)
                {
                    HandleDefeat();
                }
            }
        }

        // =====================================================================
        // ДЕЙСТВИЯ ИГРОКА
        // =====================================================================
        public void SelectTarget(int index)
        {
            if (index >= 0 && index < enemies.Count && enemies[index].IsAlive)
            {
                selectedTargetIndex = index;
                BattleUIController.Instance?.RefreshEnemies();
            }
        }

        public void CycleTarget(int delta)
        {
            if (enemies.Count <= 1) return;
            for (int step = 1; step <= enemies.Count; step++)
            {
                int next = (selectedTargetIndex + delta * step + enemies.Count * 4) % enemies.Count;
                if (enemies[next].IsAlive)
                {
                    SelectTarget(next);
                    AudioManager.Instance?.PlayMenuCursor();
                    return;
                }
            }
        }

        private BattleActor GetValidTarget()
        {
            if (selectedTargetIndex >= 0 && selectedTargetIndex < enemies.Count && enemies[selectedTargetIndex].IsAlive)
                return enemies[selectedTargetIndex];

            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i].IsAlive)
                {
                    selectedTargetIndex = i;
                    return enemies[i];
                }
            }
            return null;
        }

        public void PlayerBasicAttack()
        {
            if (!playerReady || !InBattle) return;
            var target = GetValidTarget();
            if (target == null) return;

            var session = GameSession.EnsureExists();
            DamageType dmgType = GameDatabase.Items.TryGetValue(session.equippedWeaponId, out var w)
                ? w.damageType
                : DamageType.Physical;

            int rawDamage = CalculatePlayerAttackDamage(session.TotalAtk, 1.0f, dmgType);
            ApplyDamageToEnemy(target, rawDamage, dmgType, "Вы наносите удар");
            FinishPlayerTurn();
        }

        public void PlayerUseSkill(SkillData skill)
        {
            if (!playerReady || !InBattle) return;
            var session = GameSession.EnsureExists();
            if (session.mp < skill.mpCost)
            {
                BattleUIController.Instance?.LogMessage("<color=#aaaaff>Недостаточно Рассудка (MP)!</color>");
                return;
            }

            session.mp -= skill.mpCost;
            WaitModePaused = false;

            if (skill.restoresMp)
            {
                session.mp = Mathf.Min(session.maxMp, session.mp + skill.healAmount);
                playerEmotion = EmotionState.Neutral;
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxHeal);
                BattleUIController.Instance?.PlayHeroVFX("Heal");
                BattleUIController.Instance?.SpawnHeroFloatingText($"+{skill.healAmount} MP", new Color(0.45f, 0.8f, 1f));
                BattleUIController.Instance?.LogMessage($"<color=#88ccff>Концентрация! Восстановлено {skill.healAmount} MP, разум ясен.</color>");
                FinishPlayerTurn();
                return;
            }

            if (skill.healAmount > 0)
            {
                session.hp = Mathf.Min(session.maxHp, session.hp + skill.healAmount);
                playerBleedTurns = 0;
                playerEmotion = EmotionState.Neutral;
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxHeal);
                BattleUIController.Instance?.PlayHeroVFX("Heal");
                BattleUIController.Instance?.SpawnHeroFloatingText($"+{skill.healAmount} HP", new Color(0.45f, 1f, 0.55f));
                BattleUIController.Instance?.LogMessage($"<color=#88ff88>{skill.displayName}: восстановлено {skill.healAmount} HP и сняты раны.</color>");
                FinishPlayerTurn();
                return;
            }

            var target = GetValidTarget();
            if (target == null) return;

            DamageType effType = session.HasSilverBlade ? DamageType.HolySilver : skill.damageType;
            int dmg = CalculatePlayerAttackDamage(session.TotalAtk, skill.damageMultiplier, effType);
            string vfx = skill.breaksAtb ? "Gun" : (effType == DamageType.Fire ? "Fire" : (skill.appliesBleed ? "Slash" : "Impact"));
            if (skill.breaksAtb) AudioManager.Instance?.PlayShot();
            ApplyDamageToEnemy(target, dmg, effType, $"Навык «{skill.displayName}»", skill.breaksAtb, vfx);

            if (skill.breaksAtb && target.IsAlive)
            {
                target.atbGauge = Mathf.Max(0f, target.atbGauge - 0.60f);
                if (target.isChargingUltimate)
                {
                    target.isChargingUltimate = false;
                    BattleUIController.Instance?.LogMessage("<color=#ffdd55><b>BREAK!</b> Заряд сокрушительной атаки врага сбит!</color>");
                }
                else
                {
                    BattleUIController.Instance?.LogMessage("<color=#ffdd55><b>BREAK!</b> Шкала хода врага отброшена назад!</color>");
                }
                BattleUIController.Instance?.SpawnFloatingText(target, "BREAK!", new Color(1f, 0.85f, 0.25f));
            }

            if (skill.appliesBleed && target.IsAlive)
            {
                target.bleedTurns = 3;
                BattleUIController.Instance?.LogMessage($"<color=#ff6666>{target.displayName} истекает кровью!</color>");
            }

            FinishPlayerTurn();
        }

        public void PlayerUseItem(string itemId)
        {
            if (!playerReady || !InBattle) return;
            if (!GameDatabase.Items.TryGetValue(itemId, out var item)) return;
            var session = GameSession.EnsureExists();

            if (item.kind == ItemKind.Weapon || item.kind == ItemKind.Armor)
            {
                session.EquipItem(itemId);
                WaitModePaused = false;
                AudioManager.Instance?.PlayEquip();
                BattleUIController.Instance?.LogMessage($"<color=#ffdd88>Экипировано бесплатно (без траты хода): {item.displayName}!</color>");
                BattleUIController.Instance?.RefreshBars();
                return;
            }

            if (!session.ConsumeItem(itemId)) return;
            WaitModePaused = false;

            if (item.damage > 0)
            {
                var target = GetValidTarget();
                if (target != null)
                {
                    AudioManager.Instance?.PlayFire();
                    ApplyDamageToEnemy(target, item.damage, item.damageType, $"Брошена «{item.displayName}»", false, "Fire");
                }
            }
            else
            {
                if (item.healHp > 0)
                {
                    session.hp = Mathf.Min(session.maxHp, session.hp + item.healHp);
                    BattleUIController.Instance?.SpawnHeroFloatingText($"+{item.healHp} HP", new Color(0.45f, 1f, 0.55f));
                }
                if (item.healMp > 0)
                {
                    session.mp = Mathf.Min(session.maxMp, session.mp + item.healMp);
                    BattleUIController.Instance?.SpawnHeroFloatingText($"+{item.healMp} MP", new Color(0.45f, 0.8f, 1f));
                }
                if (item.curesStatus)
                {
                    playerBleedTurns = 0;
                    playerEmotion = EmotionState.Neutral;
                }
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxHeal);
                BattleUIController.Instance?.PlayHeroVFX("Heal");
                BattleUIController.Instance?.LogMessage($"<color=#88ff88>Использовано «{item.displayName}».</color>");
            }

            FinishPlayerTurn();
        }

        public void PlayerGuard()
        {
            if (!playerReady || !InBattle) return;
            isGuarding = true;
            playerEmotion = EmotionState.Despair; // Высокая защита
            var session = GameSession.EnsureExists();
            session.mp = Mathf.Min(session.maxMp, session.mp + 4);
            AudioManager.Instance?.PlayGuard();
            BattleUIController.Instance?.LogMessage("<color=#aaccff>Вы встали в глухую защиту (-65% входящего урона, +4 MP).</color>");
            BattleUIController.Instance?.SpawnHeroFloatingText("ЗАЩИТА", new Color(0.55f, 0.8f, 1f));
            FinishPlayerTurn();
        }

        public void PlayerAttemptFlee()
        {
            if (!playerReady || !InBattle) return;
            if (IsBossBattle)
            {
                BattleUIController.Instance?.LogMessage("<color=#ff6666>От Владыки локации не сбежать!</color>");
                return;
            }

            if (UnityEngine.Random.value < 0.72f)
            {
                BattleUIController.Instance?.LogMessage("Вы скрылись во мраке...");
                EndBattleVictoryOrFlee(false);
            }
            else
            {
                BattleUIController.Instance?.LogMessage("<color=#ff8855>Побег не удался!</color>");
                FinishPlayerTurn();
            }
        }

        private int CalculatePlayerAttackDamage(int atk, float mult, DamageType type)
        {
            if (playerEmotion == EmotionState.Fear && UnityEngine.Random.value < 0.15f)
            {
                BattleUIController.Instance?.LogMessage("<color=#bbbbbb>Страх сковал руки — промах!</color>");
                return 0;
            }

            float emotionMult = 1f;
            if (playerEmotion == EmotionState.Fury) emotionMult = 1.35f;
            else if (playerEmotion == EmotionState.Despair) emotionMult = 0.85f;

            float variance = UnityEngine.Random.Range(0.90f, 1.12f);
            return Mathf.Max(1, Mathf.RoundToInt(atk * mult * emotionMult * variance));
        }

        private void ApplyDamageToEnemy(BattleActor target, int rawDamage, DamageType dmgType, string actionLabel, bool isGunShot = false, string vfxKind = "Slash")
        {
            if (rawDamage <= 0)
            {
                BattleUIController.Instance?.SpawnFloatingText(target, "ПРОМАХ", Color.gray);
                BattleUIController.Instance?.RefreshEnemies();
                return;
            }

            var session = GameSession.EnsureExists();

            // МЕХАНИКА БОССА 3: Убивается только Освящённым серебряным клинком
            if (target.bossMechanic == BossMechanicType.UniqueWeaponOnly && !session.HasSilverBlade && dmgType != DamageType.HolySilver)
            {
                target.hp = Mathf.Max(1, target.hp - 1);
                if (!isGunShot && vfxKind != "Fire") AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxAttack);
                BattleUIController.Instance?.PlayEnemyHitEffect(target, false, "Dark");
                BattleUIController.Instance?.SpawnFloatingText(target, "-1 (ИММУН)", new Color(0.8f, 0.6f, 1f));
                BattleUIController.Instance?.LogMessage($"<color=#cc99ff>{actionLabel}: Проклятый барьер гасит удар! Всего 1 урона! Нужен Освящённый серебряный клинок!</color>");
                BattleUIController.Instance?.RefreshEnemies();
                return;
            }

            int finalDamage = Mathf.Max(1, rawDamage - target.def / 2);

            // МЕХАНИКА БОССА 1 (Призыватель): Щит пока живы миньоны
            if (target.bossMechanic == BossMechanicType.Summoner)
            {
                bool hasMinions = enemies.Exists(e => e.IsAlive && !e.isBoss);
                if (hasMinions)
                {
                    finalDamage = Mathf.Max(1, Mathf.RoundToInt(finalDamage * 0.25f));
                    BattleUIController.Instance?.LogMessage("<color=#cc88ff>Живые вороны-слуги принимают 75% урона на себя!</color>");
                }
            }

            if (target.bossMechanic == BossMechanicType.UniqueWeaponOnly && session.HasSilverBlade)
            {
                finalDamage = Mathf.RoundToInt(finalDamage * 1.45f);
            }

            float critChance = Mathf.Clamp(0.08f + session.TotalAgi * 0.005f, 0.08f, 0.30f);
            bool isCrit = UnityEngine.Random.value < critChance;
            if (isCrit)
            {
                finalDamage = Mathf.RoundToInt(finalDamage * 1.45f);
            }

            target.hp = Mathf.Max(0, target.hp - finalDamage);
            if (!isGunShot && vfxKind != "Fire")
            {
                if (isCrit && AudioManager.Instance?.sfxCrit != null) AudioManager.Instance.PlayCrit();
                else AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxAttack);
            }

            bool heavy = isCrit || finalDamage >= 32;
            BattleUIController.Instance?.PlayEnemyHitEffect(target, heavy, vfxKind);
            string dmgLabel = isCrit ? $"КРИТ! -{finalDamage}" : $"-{finalDamage}";
            Color dmgColor = isCrit ? new Color(1f, 0.88f, 0.22f) : (vfxKind == "Fire" ? new Color(1f, 0.55f, 0.22f) : Color.white);
            BattleUIController.Instance?.SpawnFloatingText(target, dmgLabel, dmgColor);
            BattleUIController.Instance?.LogMessage($"{actionLabel} по <b>{target.displayName}</b>: <color=#ffdd55>{finalDamage} урона</color>{(isCrit ? " <b>(КРИТ!)</b>" : "")}!");

            // Проверка смерти врага / отсечения части тела / перехода фазы Босса 4
            if (target.hp <= 0)
            {
                // МЕХАНИКА БОССА 4: 3 фазы боя!
                if (target.bossMechanic == BossMechanicType.ThreePhaseFinal && target.bossPhase < 3)
                {
                    AdvanceBoss4Phase(target);
                    BattleUIController.Instance?.RefreshEnemies();
                    return;
                }

                totalXpEarned += target.xpReward;
                if (target.isBodyPart)
                {
                    AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxDismember);
                    BattleUIController.Instance?.PlayEnemyVFX(target, "Dark");
                    BattleUIController.Instance?.LogMessage($"<color=#ff4444>ЧАСТЬ ТЕЛА ОТСЕЧЕНА: {target.displayName} уничтожена!</color>");
                }
                else
                {
                    BattleUIController.Instance?.PlayEnemyVFX(target, "Dark");
                    BattleUIController.Instance?.LogMessage($"<color=#88ff88>{target.displayName} повержен!</color>");
                }
            }

            BattleUIController.Instance?.RefreshEnemies();
        }

        private void AdvanceBoss4Phase(BattleActor boss)
        {
            boss.bossPhase++;
            boss.atbGauge = 0f;
            boss.isChargingUltimate = false;
            AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxDismember);
            AudioManager.Instance?.PlayBossMusic(4, boss.bossPhase);

            if (boss.bossPhase == 2)
            {
                boss.displayName = "Король Пепла (Фаза II: Ярость)";
                boss.maxHp = 240;
                boss.hp = 240;
                boss.atk = 42;
                boss.def = 8;
                boss.atbSpeed = 0.36f;
                boss.spritePath = "Bosses/Boss4_Phase2";
                BattleUIController.Instance?.LogMessage("<color=#ff5533><b>ФАЗА II!</b> Броня Короля Пепла рушится — его скорость и ярость удваиваются!</color>");
            }
            else if (boss.bossPhase == 3)
            {
                boss.displayName = "Король Пепла (Фаза III: Кошмар)";
                boss.maxHp = 280;
                boss.hp = 280;
                boss.atk = 48;
                boss.def = 10;
                boss.atbSpeed = 0.32f;
                boss.spritePath = "Bosses/Boss4_Phase3";
                BattleUIController.Instance?.LogMessage("<color=#ff2266><b>ФАЗА III!</b> Истинный облик Кошмара! Следите за зарядом Затмения и используйте Защиту!</color>");
            }
        }

        private void FinishPlayerTurn()
        {
            playerReady = false;
            playerAtb = 0f;
            postAttackDelay = 0.35f;

            // Кровотечение на врагах
            foreach (var e in enemies)
            {
                if (e.IsAlive && e.bleedTurns > 0)
                {
                    e.bleedTurns--;
                    int b = 10;
                    e.hp = Mathf.Max(0, e.hp - b);
                    BattleUIController.Instance?.SpawnFloatingText(e, $"-{b} КРОВОТОК", new Color(1f, 0.25f, 0.35f));
                    BattleUIController.Instance?.LogMessage($"<color=#ff7777>{e.displayName} теряет {b} HP от кровотечения.</color>");
                }
            }

            if (!enemies.Exists(e => e.IsAlive))
            {
                EndBattleVictoryOrFlee(true);
                return;
            }

            BattleUIController.Instance?.RefreshEnemies();
            BattleUIController.Instance?.RefreshBars();
        }

        // =====================================================================
        // ХОДЫ ВРАГОВ И ОСОБЫЕ МЕХАНИКИ БОССОВ
        // =====================================================================
        private void ExecuteEnemyTurn(BattleActor enemy)
        {
            enemy.turnCounter++;
            var session = GameSession.EnsureExists();

            // МЕХАНИКА БОССА 1: Призыватель
            if (enemy.bossMechanic == BossMechanicType.Summoner)
            {
                int minionCount = enemies.FindAll(e => e.IsAlive && !e.isBoss).Count;
                if (minionCount < 2 && enemy.turnCounter % 2 == 1)
                {
                    AddEnemyFromTemplate("boss1_minion", "");
                    AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxEncounter);
                    BattleUIController.Instance?.LogMessage("<color=#cc66ff>Мать Воронов призывает Ворона-слугу на подмогу!</color>");
                    BattleUIController.Instance?.RefreshEnemies();
                    return;
                }
                else if (minionCount > 0 && enemy.hp < enemy.maxHp)
                {
                    enemy.hp = Mathf.Min(enemy.maxHp, enemy.hp + 12);
                    BattleUIController.Instance?.LogMessage("<color=#cc66ff>Мать Воронов поглощает силу слуг и восстанавливает 12 HP!</color>");
                }
            }

            // МЕХАНИКА БОССА 3: Небольшая регенерация без Серебряного клинка
            if (enemy.bossMechanic == BossMechanicType.UniqueWeaponOnly && !session.HasSilverBlade)
            {
                enemy.hp = Mathf.Min(enemy.maxHp, enemy.hp + 10);
                BattleUIController.Instance?.LogMessage("<color=#cc99ff>Бессмертный Епископ исцеляется проклятием (+10 HP)!</color>");
            }

            // МЕХАНИКА БОССА 4 (Фаза 3): Телеграфируемая ультимативная атака
            if (enemy.bossMechanic == BossMechanicType.ThreePhaseFinal && enemy.bossPhase == 3)
            {
                if (!enemy.isChargingUltimate && enemy.turnCounter % 3 == 2)
                {
                    enemy.isChargingUltimate = true;
                    BattleUIController.Instance?.LogMessage("<color=#ff3344><b>ВНИМАНИЕ!</b> Король Пепла копит пламя Затмения — приготовьте Защиту!</color>");
                    return;
                }
                else if (enemy.isChargingUltimate)
                {
                    enemy.isChargingUltimate = false;
                    DealDamageToPlayer(enemy, Mathf.RoundToInt(enemy.atk * 1.85f), "Кара Затмения", true, false);
                    return;
                }
            }

            // Обычная или специальная атака врага / части тела
            BattleUIController.Instance?.PlayEnemyAttackTelegraph(enemy);
            bool bleed = enemy.appliesBleed || (enemy.bossMechanic == BossMechanicType.ThreePhaseFinal && enemy.bossPhase >= 2);
            bool fear = enemy.bossMechanic == BossMechanicType.ThreePhaseFinal || enemy.bodyPartId == "torso";
            DealDamageToPlayer(enemy, enemy.atk, enemy.attackName, bleed, fear);

            if (enemy.slowsPlayer)
            {
                playerAtb = Mathf.Max(0f, playerAtb - 0.25f);
                BattleUIController.Instance?.LogMessage("<color=#ffaa55>Цепь оглушает вас — шкала ATB отброшена!</color>");
            }
        }

        private void DealDamageToPlayer(BattleActor attacker, int rawAtk, string attackName, bool bleed, bool fear)
        {
            var session = GameSession.EnsureExists();
            float defMult = playerEmotion == EmotionState.Fury ? 0.8f : (playerEmotion == EmotionState.Despair ? 1.25f : 1f);
            int effectiveDef = Mathf.RoundToInt(session.TotalDef * defMult);

            int dmg = Mathf.Max(2, rawAtk - effectiveDef / 2 + UnityEngine.Random.Range(-2, 3));
            if (isGuarding)
            {
                dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * 0.35f));
                isGuarding = false;
            }

            session.hp = Mathf.Max(0, session.hp - dmg);
            AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxEnemyHit);
            BattleUIController.Instance?.PlayHeroHurtEffect();
            BattleUIController.Instance?.SpawnHeroFloatingText($"-{dmg}", new Color(1f, 0.28f, 0.28f));

            BattleUIController.Instance?.LogMessage($"<color=#ff7755>{attacker.displayName}</color> использует «{attackName}»: <b>-{dmg} HP</b>!");

            if (bleed && UnityEngine.Random.value < 0.45f)
            {
                playerBleedTurns = 2;
                BattleUIController.Instance?.LogMessage("<color=#ff4444>Вы получили Кровотечение!</color>");
            }
            if (fear && UnityEngine.Random.value < 0.35f)
            {
                playerEmotion = EmotionState.Fear;
                BattleUIController.Instance?.LogMessage("<color=#cc88ff>Вас охватывает Страх (ATB быстрее, но возможен промах).</color>");
            }

            if (session.hp <= 0)
            {
                HandleDefeat();
            }
        }

        private void EndBattleVictoryOrFlee(bool victory)
        {
            InBattle = false;
            WaitModePaused = false;
            var session = GameSession.EnsureExists();

            if (victory)
            {
                session.battlesWon++;
                if (UnityEngine.Random.value < 0.45f)
                {
                    session.AddItem("crimson_flask", 1);
                }
                bool lvlUp = session.GainXp(totalXpEarned);
                if (lvlUp)
                {
                    AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxLevelUp);
                }
                else
                {
                    AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxVictory);
                }

                BattleUIController.Instance?.ShowVictoryBanner(totalXpEarned, lvlUp, () =>
                {
                    AudioManager.Instance?.PlayExploreMusic(currentLocation);
                    onBattleCompleteCallback?.Invoke();
                });
            }
            else
            {
                BattleUIController.Instance?.CloseBattle();
                AudioManager.Instance?.PlayExploreMusic(currentLocation);
                onBattleCompleteCallback?.Invoke();
            }
        }

        private void HandleDefeat()
        {
            InBattle = false;
            WaitModePaused = false;
            AudioManager.Instance?.PlaySFX(AudioManager.Instance.sfxGameOver);
            BattleUIController.Instance?.CloseBattle();
            OverworldHUDController.Instance?.ShowGameOverScreen();
        }
    }
}
