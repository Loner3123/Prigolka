using System;
using System.Collections.Generic;

namespace AshenCrown.Data
{
    [Serializable]
    public class BodyPartTemplate
    {
        public string partId;
        public string partName;
        public int maxHp;
        public int atk;
        public float atbSpeed;
        public string attackName;
        public bool appliesBleed;
        public bool slowsPlayer;
        public string spriteResourcePath;
    }

    [Serializable]
    public class EnemyTemplate
    {
        public string id;
        public string displayName;
        public int locationIndex;
        public int maxHp;
        public int atk;
        public int def;
        public float atbSpeed; // fill rate per second (e.g. 0.25 = 4 sec turn)
        public int xpReward;
        public string spriteName;
        public bool isBoss;
        public BossMechanicType bossMechanic = BossMechanicType.None;
        public string loreHint;
        public List<BodyPartTemplate> bodyParts = new List<BodyPartTemplate>();
    }

    public static class EnemyDatabase
    {
        public static readonly Dictionary<string, EnemyTemplate> Enemies = new Dictionary<string, EnemyTemplate>();

        static EnemyDatabase()
        {
            // Location 1: Ashen Woods
            Add(new EnemyTemplate
            {
                id = "crow",
                displayName = "Одержимый ворон",
                locationIndex = 1,
                maxHp = 38,
                atk = 10,
                def = 1,
                atbSpeed = 0.30f,
                xpReward = 22,
                spriteName = "Enemies/PossessedCrow"
            });
            Add(new EnemyTemplate
            {
                id = "wolf",
                displayName = "Гнилой волк",
                locationIndex = 1,
                maxHp = 52,
                atk = 13,
                def = 2,
                atbSpeed = 0.27f,
                xpReward = 28,
                spriteName = "Enemies/RotWolf"
            });
            Add(new EnemyTemplate
            {
                id = "brigand",
                displayName = "Бледный разбойник",
                locationIndex = 1,
                maxHp = 64,
                atk = 15,
                def = 4,
                atbSpeed = 0.23f,
                xpReward = 35,
                spriteName = "Enemies/PaleBrigand"
            });

            // Location 2: Flesh Catacombs
            Add(new EnemyTemplate
            {
                id = "skeleton",
                displayName = "Костяной ползун",
                locationIndex = 2,
                maxHp = 78,
                atk = 19,
                def = 5,
                atbSpeed = 0.28f,
                xpReward = 45,
                spriteName = "Enemies/BoneCrawler"
            });
            Add(new EnemyTemplate
            {
                id = "priest",
                displayName = "Чумной жрец",
                locationIndex = 2,
                maxHp = 92,
                atk = 22,
                def = 6,
                atbSpeed = 0.25f,
                xpReward = 55,
                spriteName = "Enemies/PlaguePriest"
            });
            Add(new EnemyTemplate
            {
                id = "warden",
                displayName = "Страж склепа",
                locationIndex = 2,
                maxHp = 115,
                atk = 25,
                def = 10,
                atbSpeed = 0.21f,
                xpReward = 70,
                spriteName = "Enemies/CryptWarden"
            });

            // Location 3: Sunken Cathedral
            Add(new EnemyTemplate
            {
                id = "cultist",
                displayName = "Кровавый сектант",
                locationIndex = 3,
                maxHp = 120,
                atk = 28,
                def = 8,
                atbSpeed = 0.30f,
                xpReward = 80,
                spriteName = "Enemies/BloodCultist"
            });
            Add(new EnemyTemplate
            {
                id = "gargoyle",
                displayName = "Каменная горгулья",
                locationIndex = 3,
                maxHp = 150,
                atk = 31,
                def = 13,
                atbSpeed = 0.25f,
                xpReward = 95,
                spriteName = "Enemies/StoneGargoyle"
            });
            Add(new EnemyTemplate
            {
                id = "relic_guardian",
                displayName = "Хранитель реликвии",
                locationIndex = 3,
                maxHp = 185,
                atk = 34,
                def = 14,
                atbSpeed = 0.26f,
                xpReward = 140,
                spriteName = "Enemies/RelicGuardian",
                loreHint = "Хранит Освящённый серебряный клинок!"
            });

            // Location 4: Throne of Madness
            Add(new EnemyTemplate
            {
                id = "phantom",
                displayName = "Плачущий фантом",
                locationIndex = 4,
                maxHp = 170,
                atk = 36,
                def = 12,
                atbSpeed = 0.33f,
                xpReward = 120,
                spriteName = "Enemies/WeepingPhantom"
            });
            Add(new EnemyTemplate
            {
                id = "nightmare",
                displayName = "Кошмар Бездны",
                locationIndex = 4,
                maxHp = 210,
                atk = 42,
                def = 15,
                atbSpeed = 0.28f,
                xpReward = 150,
                spriteName = "Enemies/AbyssalNightmare"
            });

            // =================================================================
            // 4 UNIQUE BOSSES
            // =================================================================

            // BOSS 1: Summoner
            Add(new EnemyTemplate
            {
                id = "boss_1",
                displayName = "Мать Воронов",
                locationIndex = 1,
                maxHp = 180,
                atk = 18,
                def = 5,
                atbSpeed = 0.24f,
                xpReward = 120,
                spriteName = "Bosses/Boss1_RavenMother",
                isBoss = true,
                bossMechanic = BossMechanicType.Summoner,
                loreHint = "Призывает воронов. Пока живы слуги, её защита многократно усилена!"
            });
            Add(new EnemyTemplate
            {
                id = "boss1_minion",
                displayName = "Ворон-слуга",
                locationIndex = 1,
                maxHp = 36,
                atk = 11,
                def = 1,
                atbSpeed = 0.29f,
                xpReward = 15,
                spriteName = "Bosses/Boss1_RavenMinion"
            });

            // BOSS 2: Dismemberment (Fear & Hunger style)
            var boss2 = new EnemyTemplate
            {
                id = "boss_2",
                displayName = "Палач Безликий",
                locationIndex = 2,
                maxHp = 260,
                atk = 26,
                def = 8,
                atbSpeed = 0.22f,
                xpReward = 220,
                spriteName = "Bosses/Boss2_Torso",
                isBoss = true,
                bossMechanic = BossMechanicType.Dismemberment,
                loreHint = "Неумолимый исполин. Отсеки все его части тела (руки, ноги, торс), чтобы убить!"
            };
            boss2.bodyParts.Add(new BodyPartTemplate
            {
                partId = "left_arm",
                partName = "Рука с тесаком",
                maxHp = 75,
                atk = 26,
                atbSpeed = 0.25f,
                attackName = "Кровавый взмах тесаком",
                appliesBleed = true,
                spriteResourcePath = "Bosses/Boss2_LeftArm"
            });
            boss2.bodyParts.Add(new BodyPartTemplate
            {
                partId = "right_arm",
                partName = "Рука с цепью",
                maxHp = 75,
                atk = 20,
                atbSpeed = 0.27f,
                attackName = "Удар цепным цепом",
                slowsPlayer = true,
                spriteResourcePath = "Bosses/Boss2_RightArm"
            });
            boss2.bodyParts.Add(new BodyPartTemplate
            {
                partId = "legs",
                partName = "Ноги колосса",
                maxHp = 65,
                atk = 18,
                atbSpeed = 0.20f,
                attackName = "Сокрушающий топот",
                spriteResourcePath = "Bosses/Boss2_Legs"
            });
            boss2.bodyParts.Add(new BodyPartTemplate
            {
                partId = "torso",
                partName = "Голова и торс",
                maxHp = 110,
                atk = 16,
                atbSpeed = 0.19f,
                attackName = "Крик железной клетки",
                spriteResourcePath = "Bosses/Boss2_Torso"
            });
            Add(boss2);

            // BOSS 3: Unique Weapon Only
            Add(new EnemyTemplate
            {
                id = "boss_3",
                displayName = "Бессмертный Епископ",
                locationIndex = 3,
                maxHp = 280,
                atk = 33,
                def = 10,
                atbSpeed = 0.26f,
                xpReward = 320,
                spriteName = "Bosses/Boss3_ImmortalBishop",
                isBoss = true,
                bossMechanic = BossMechanicType.UniqueWeaponOnly,
                loreHint = "Проклят бессмертием. Обычная сталь наносит ему лишь 1 ед. урона — найди Освящённый серебряный клинок!"
            });

            // BOSS 4: 3-Phase Final Boss
            Add(new EnemyTemplate
            {
                id = "boss_4",
                displayName = "Король Пепла",
                locationIndex = 4,
                maxHp = 240, // Phase 1 HP; transitions through Phase 2 (240) and Phase 3 (280)
                atk = 34,
                def = 18,
                atbSpeed = 0.22f,
                xpReward = 500,
                spriteName = "Bosses/Boss4_Phase1",
                isBoss = true,
                bossMechanic = BossMechanicType.ThreePhaseFinal,
                loreHint = "Владыка Пепла. Готовься к 3 фазам боя с меняющимися характеристиками!"
            });
        }

        private static void Add(EnemyTemplate t)
        {
            Enemies[t.id] = t;
        }

        public static List<string> GetEncounterPoolForLocation(int locIndex)
        {
            switch (locIndex)
            {
                case 1: return new List<string> { "crow", "wolf", "brigand" };
                case 2: return new List<string> { "skeleton", "priest", "warden" };
                case 3: return new List<string> { "cultist", "gargoyle" };
                default: return new List<string> { "phantom", "nightmare" };
            }
        }
    }
}
