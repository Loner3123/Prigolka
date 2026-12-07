using System;
using System.Collections.Generic;
using UnityEngine;

namespace AshenCrown.Data
{
    public enum DamageType
    {
        Physical,
        Bleed,
        Fire,
        HolySilver,
        Curse
    }

    public enum EmotionState
    {
        Neutral,
        Fury,     // +35% ATK, -20% DEF
        Fear,     // +20% ATB Speed, -15% Accuracy
        Despair   // -20% ATK, +25% DEF
    }

    public enum ItemKind
    {
        Consumable,
        Weapon,
        Armor
    }

    public enum BossMechanicType
    {
        None,
        Summoner,          // Boss 1: summons minions, shield while minions live
        Dismemberment,     // Boss 2: Fear & Hunger style — kill by severing all body parts
        UniqueWeaponOnly,  // Boss 3: immune to normal weapons, requires Hallowed Silver Blade
        ThreePhaseFinal    // Boss 4: 3 distinct phases with changing stats, sprites, and ultimates
    }

    [Serializable]
    public class ItemData
    {
        public string id;
        public string displayName;
        public string description;
        public ItemKind kind;
        public int atkBonus;
        public int defBonus;
        public int agiBonus;
        public int healHp;
        public int healMp;
        public int damage;
        public bool curesStatus;
        public DamageType damageType = DamageType.Physical;
    }

    [Serializable]
    public class SkillData
    {
        public string id;
        public string displayName;
        public string description;
        public int mpCost;
        public float damageMultiplier;
        public int healAmount;
        public bool appliesBleed;
        public bool restoresMp;
        public bool breaksAtb;
        public DamageType damageType;
    }

    [Serializable]
    public class InventorySlot
    {
        public string itemId;
        public int count;
    }

    public static class GameDatabase
    {
        public static readonly Dictionary<string, ItemData> Items = new Dictionary<string, ItemData>();
        public static readonly List<SkillData> Skills = new List<SkillData>();

        static GameDatabase()
        {
            RegisterItem(new ItemData
            {
                id = "rusted_cleaver",
                displayName = "Ржавый тесак",
                description = "Стартовое оружие охотника. +5 АТК.",
                kind = ItemKind.Weapon,
                atkBonus = 5
            });
            RegisterItem(new ItemData
            {
                id = "executioner_blade",
                displayName = "Клинок Палача",
                description = "Тяжёлый меч из Пепельного леса. +11 АТК.",
                kind = ItemKind.Weapon,
                atkBonus = 11,
                damageType = DamageType.Bleed
            });
            RegisterItem(new ItemData
            {
                id = "blood_halberd",
                displayName = "Кровавая алебарда",
                description = "Оружие из Катакомб плоти. +18 АТК, +2 ЛВК.",
                kind = ItemKind.Weapon,
                atkBonus = 18,
                agiBonus = 2
            });
            RegisterItem(new ItemData
            {
                id = "silver_blade",
                displayName = "Освящённый серебряный клинок",
                description = "Единственное оружие, пробивающее проклятие Епископа. +25 АТК.",
                kind = ItemKind.Weapon,
                atkBonus = 25,
                damageType = DamageType.HolySilver
            });
            RegisterItem(new ItemData
            {
                id = "ashen_greatsword",
                displayName = "Двуручник Пепла",
                description = "Древний клинок Тронного зала. +34 АТК.",
                kind = ItemKind.Weapon,
                atkBonus = 34
            });

            // Armors
            RegisterItem(new ItemData
            {
                id = "tattered_coat",
                displayName = "Рваный плащ охотника",
                description = "Пропитанная кровью ткань. +2 ЗАЩ.",
                kind = ItemKind.Armor,
                defBonus = 2
            });
            RegisterItem(new ItemData
            {
                id = "crypt_plate",
                displayName = "Латы склепа",
                description = "Грубая железная броня катакомб. +7 ЗАЩ.",
                kind = ItemKind.Armor,
                defBonus = 7
            });
            RegisterItem(new ItemData
            {
                id = "cathedral_vestment",
                displayName = "Облачение собора",
                description = "Защищает от проклятий и страха. +12 ЗАЩ, +3 ЛВК.",
                kind = ItemKind.Armor,
                defBonus = 12,
                agiBonus = 3
            });
            RegisterItem(new ItemData
            {
                id = "abyssal_carapace",
                displayName = "Панцирь Бездны",
                description = "Тёмная броня королевской стражи. +18 ЗАЩ.",
                kind = ItemKind.Armor,
                defBonus = 18
            });

            // Consumables
            RegisterItem(new ItemData
            {
                id = "crimson_flask",
                displayName = "Алая фляга",
                description = "Восстанавливает 55 HP.",
                kind = ItemKind.Consumable,
                healHp = 55
            });
            RegisterItem(new ItemData
            {
                id = "lucidity_elixir",
                displayName = "Эликсир ясности",
                description = "Восстанавливает 30 MP и снимает Страх/Кровотечение.",
                kind = ItemKind.Consumable,
                healMp = 30,
                curesStatus = true
            });
            RegisterItem(new ItemData
            {
                id = "torn_bandage",
                displayName = "Окровавленный бинт",
                description = "Останавливает кровотечение и лечит 25 HP.",
                kind = ItemKind.Consumable,
                healHp = 25,
                curesStatus = true
            });
            RegisterItem(new ItemData
            {
                id = "fire_urn",
                displayName = "Урна с чёрным огнём",
                description = "Наносит 45 огненного урона врагу.",
                kind = ItemKind.Consumable,
                damage = 45,
                damageType = DamageType.Fire
            });

            // Skills
            Skills.Add(new SkillData
            {
                id = "gun_break",
                displayName = "Выстрел (BREAK!)",
                description = "Выстрел из пистолета: 120% урона, сбивает заряд и отбрасывает ATB врага (-60%).",
                mpCost = 4,
                damageMultiplier = 1.20f,
                breaksAtb = true,
                damageType = DamageType.Physical
            });
            Skills.Add(new SkillData
            {
                id = "heavy_slash",
                displayName = "Рассечение",
                description = "Мощный удар оружием (175% урона). Стоит 6 MP.",
                mpCost = 6,
                damageMultiplier = 1.75f,
                damageType = DamageType.Physical
            });
            Skills.Add(new SkillData
            {
                id = "crimson_cut",
                displayName = "Кровавый разрез",
                description = "135% урона + вызывает сильное кровотечение. Стоит 8 MP.",
                mpCost = 8,
                damageMultiplier = 1.35f,
                appliesBleed = true,
                damageType = DamageType.Bleed
            });
            Skills.Add(new SkillData
            {
                id = "kindle_flame",
                displayName = "Искра костра",
                description = "Восстанавливает 45 HP и снимает негативные эффекты. Стоит 10 MP.",
                mpCost = 10,
                healAmount = 45,
                damageType = DamageType.Fire
            });
            Skills.Add(new SkillData
            {
                id = "focus_mind",
                displayName = "Концентрация",
                description = "Восстанавливает 18 MP и успокаивает разум.",
                mpCost = 0,
                restoresMp = true,
                healAmount = 18
            });
        }

        private static void RegisterItem(ItemData item)
        {
            Items[item.id] = item;
        }
    }
}
