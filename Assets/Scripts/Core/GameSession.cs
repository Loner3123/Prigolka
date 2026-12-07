using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using AshenCrown.Data;

namespace AshenCrown.Core
{
    /// <summary>
    /// Хранит прогресс прохождения, характеристики героя, инвентарь,
    /// экипировку и чекпоинты у костров (как в Dark Souls / Black Souls).
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }

        [Header("Характеристики героя")]
        public int level = 1;
        public int xp = 0;
        public int xpToNext = 60;
        public int statPoints = 0;

        public int maxHp = 100;
        public int hp = 100;
        public int maxMp = 40;
        public int mp = 40;
        public int baseAtk = 14;
        public int baseDef = 4;
        public int baseAgi = 10;

        [Header("Экипировка")]
        public string equippedWeaponId = "rusted_cleaver";
        public string equippedArmorId = "tattered_coat";

        [Header("Прогресс и статистика")]
        public int currentLocationIndex = 1;
        public float playTimeSeconds = 0f;
        public int battlesWon = 0;
        public bool gameFinished = false;

        public List<InventorySlot> inventory = new List<InventorySlot>();
        public HashSet<string> openedChests = new HashSet<string>();
        public HashSet<int> defeatedBosses = new HashSet<int>();
        public HashSet<string> defeatedElites = new HashSet<string>();

        // Позиция для следующего перехода / спавна
        public Vector3 pendingSpawnPosition = Vector3.zero;
        public bool usePendingSpawn = false;

        // Чекпоинт у последнего костра
        private string checkpointSceneName = "Loc1_AshenWoods";
        private Vector3 checkpointPosition = new Vector3(-6f, -2f, 0f);
        private int cpLevel, cpXp, cpXpToNext, cpStatPoints;
        private int cpMaxHp, cpMaxMp, cpBaseAtk, cpBaseDef, cpBaseAgi;
        private string cpWeapon, cpArmor;
        private int cpLocationIndex;
        private List<InventorySlot> cpInventory = new List<InventorySlot>();
        private HashSet<string> cpChests = new HashSet<string>();
        private HashSet<int> cpBosses = new HashSet<int>();
        private HashSet<string> cpElites = new HashSet<string>();

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            ResetNewGame();
        }

        void Update()
        {
            if (!gameFinished && SceneManager.GetActiveScene().name != "MainMenu")
            {
                playTimeSeconds += Time.deltaTime;
            }
        }

        public static GameSession EnsureExists()
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("GameSession");
                Instance = go.AddComponent<GameSession>();
            }
            return Instance;
        }

        public void ResetNewGame()
        {
            level = 1;
            xp = 0;
            xpToNext = 60;
            statPoints = 0;

            maxHp = 110;
            hp = maxHp;
            maxMp = 40;
            mp = maxMp;
            baseAtk = 15;
            baseDef = 4;
            baseAgi = 10;

            equippedWeaponId = "rusted_cleaver";
            equippedArmorId = "tattered_coat";

            currentLocationIndex = 1;
            playTimeSeconds = 0f;
            battlesWon = 0;
            gameFinished = false;

            inventory.Clear();
            AddItem("rusted_cleaver", 1);
            AddItem("tattered_coat", 1);
            AddItem("crimson_flask", 3);
            AddItem("torn_bandage", 2);
            AddItem("lucidity_elixir", 1);

            openedChests.Clear();
            defeatedBosses.Clear();
            defeatedElites.Clear();

            pendingSpawnPosition = new Vector3(-13f, 0f, 0f);
            usePendingSpawn = false;

            SaveCheckpoint("Loc1_AshenWoods", new Vector3(-13f, 0f, 0f));
        }

        public int TotalAtk
        {
            get
            {
                int bonus = GameDatabase.Items.TryGetValue(equippedWeaponId, out var w) ? w.atkBonus : 0;
                return baseAtk + bonus;
            }
        }

        public int TotalDef
        {
            get
            {
                int bonus = GameDatabase.Items.TryGetValue(equippedArmorId, out var a) ? a.defBonus : 0;
                return baseDef + bonus;
            }
        }

        public int TotalAgi
        {
            get
            {
                int wBonus = GameDatabase.Items.TryGetValue(equippedWeaponId, out var w) ? w.agiBonus : 0;
                int aBonus = GameDatabase.Items.TryGetValue(equippedArmorId, out var a) ? a.agiBonus : 0;
                return baseAgi + wBonus + aBonus;
            }
        }

        public bool HasSilverBlade => equippedWeaponId == "silver_blade";

        public void AddItem(string itemId, int amount = 1)
        {
            if (!GameDatabase.Items.ContainsKey(itemId)) return;
            var slot = inventory.Find(s => s.itemId == itemId);
            if (slot != null)
            {
                slot.count += amount;
            }
            else
            {
                inventory.Add(new InventorySlot { itemId = itemId, count = amount });
            }
        }

        public bool ConsumeItem(string itemId)
        {
            var slot = inventory.Find(s => s.itemId == itemId);
            if (slot == null || slot.count <= 0) return false;
            slot.count--;
            if (slot.count <= 0) inventory.Remove(slot);
            return true;
        }

        public int GetItemCount(string itemId)
        {
            var slot = inventory.Find(s => s.itemId == itemId);
            return slot != null ? slot.count : 0;
        }

        public void EquipItem(string itemId)
        {
            if (!GameDatabase.Items.TryGetValue(itemId, out var item)) return;
            if (item.kind == ItemKind.Weapon) equippedWeaponId = itemId;
            if (item.kind == ItemKind.Armor) equippedArmorId = itemId;
        }

        public bool GainXp(int amount)
        {
            xp += amount;
            bool leveledUp = false;
            while (xp >= xpToNext)
            {
                xp -= xpToNext;
                level++;
                xpToNext = Mathf.RoundToInt(xpToNext * 1.45f);
                statPoints += 2;
                maxHp += 15;
                maxMp += 6;
                hp = maxHp;
                mp = maxMp;
                baseAtk += 2;
                baseDef += 1;
                leveledUp = true;
            }
            return leveledUp;
        }

        public void SpendStatPoint(string stat)
        {
            if (statPoints <= 0) return;
            statPoints--;
            switch (stat)
            {
                case "ATK": baseAtk += 4; break;
                case "DEF": baseDef += 3; break;
                case "AGI": baseAgi += 3; break;
                case "HP": maxHp += 25; hp += 25; maxMp += 8; mp += 8; break;
            }
        }

        public void RestAtBonfire(string sceneName, Vector3 playerPos)
        {
            hp = maxHp;
            mp = maxMp;
            SaveCheckpoint(sceneName, playerPos);
        }

        public void SaveCheckpoint(string sceneName, Vector3 pos)
        {
            checkpointSceneName = sceneName;
            checkpointPosition = pos;
            cpLevel = level;
            cpXp = xp;
            cpXpToNext = xpToNext;
            cpStatPoints = statPoints;
            cpMaxHp = maxHp;
            cpMaxMp = maxMp;
            cpBaseAtk = baseAtk;
            cpBaseDef = baseDef;
            cpBaseAgi = baseAgi;
            cpWeapon = equippedWeaponId;
            cpArmor = equippedArmorId;
            cpLocationIndex = currentLocationIndex;

            cpInventory.Clear();
            foreach (var s in inventory)
            {
                cpInventory.Add(new InventorySlot { itemId = s.itemId, count = s.count });
            }
            cpChests = new HashSet<string>(openedChests);
            cpBosses = new HashSet<int>(defeatedBosses);
            cpElites = new HashSet<string>(defeatedElites);
        }

        public void RespawnAtCheckpoint()
        {
            level = cpLevel;
            xp = cpXp;
            xpToNext = cpXpToNext;
            statPoints = cpStatPoints;
            maxHp = cpMaxHp;
            hp = cpMaxHp;
            maxMp = cpMaxMp;
            mp = cpMaxMp;
            baseAtk = cpBaseAtk;
            baseDef = cpBaseDef;
            baseAgi = cpBaseAgi;
            equippedWeaponId = cpWeapon;
            equippedArmorId = cpArmor;
            currentLocationIndex = cpLocationIndex;

            inventory.Clear();
            foreach (var s in cpInventory)
            {
                inventory.Add(new InventorySlot { itemId = s.itemId, count = s.count });
            }
            openedChests = new HashSet<string>(cpChests);
            defeatedBosses = new HashSet<int>(cpBosses);
            defeatedElites = new HashSet<string>(cpElites);

            pendingSpawnPosition = checkpointPosition;
            usePendingSpawn = true;
            SceneManager.LoadScene(checkpointSceneName);
        }

        public void TransitionToLocation(int locIndex, string sceneName, Vector3 spawnPos)
        {
            currentLocationIndex = locIndex;
            pendingSpawnPosition = spawnPos;
            usePendingSpawn = true;
            SceneManager.LoadScene(sceneName);
        }
    }
}
