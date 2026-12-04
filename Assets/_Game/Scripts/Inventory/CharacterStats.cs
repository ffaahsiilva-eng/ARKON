using System;
using UnityEngine;
using Survival2D.Core;
using Survival2D.UI;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Computes live character attributes (Level, HP, Mana, Attack, Defense, Strength, Agility, Crit)
    /// combining base hero stats with all equipped items.
    /// </summary>
    public class CharacterStats : MonoBehaviour
    {
        public static CharacterStats Instance { get; private set; }

        [Header("Base Hero Stats")]
        public int baseLevel = 1;
        public int currentXP = 0;
        public int xpToNextLevel = 300;
        public int baseMaxMana = 180;
        public int currentMana = 180;
        public int baseAttack = 25;
        public int baseDefense = 175;
        public int baseStrength = 45;
        public int baseAgility = 38;
        public float baseCritChance = 5f;

        public int Level { get; private set; }
        public int CurrentHP { get; private set; }
        public int MaxHP { get; private set; }
        public int CurrentMana { get; private set; }
        public int MaxMana { get; private set; }
        public int Attack { get; private set; }
        public int Defense { get; private set; }
        public int Strength { get; private set; }
        public int Agility { get; private set; }
        public float CritChance { get; private set; }

        public event Action OnStatsUpdated;
        public event Action<int> OnLevelUp;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        public void Recalculate(EquipmentManager equip)
        {
            Level = Mathf.Max(1, baseLevel);

            int eqAtk = 0, eqDef = 0, eqStr = 0, eqAgi = 0, eqHp = 0, eqMana = 0;
            float eqCrit = 0f;

            if (equip != null)
            {
                foreach (var kvp in equip.EquippedItems)
                {
                    InventoryItem item = kvp.Value;
                    if (item == null || !item.IsValid) continue;
                    eqAtk += item.GetAttack();
                    eqDef += item.GetDefense();
                    eqStr += item.GetStrength();
                    eqAgi += item.GetAgility();
                    eqHp += item.GetHpBonus();
                    eqMana += item.GetManaBonus();
                    eqCrit += item.GetCritBonus();
                }
            }

            Strength = baseStrength + eqStr;
            Agility = baseAgility + eqAgi;
            Attack = baseAttack + eqAtk + Mathf.RoundToInt(eqStr * 0.5f);
            Defense = baseDefense + eqDef + Mathf.RoundToInt(eqAgi * 0.25f);
            CritChance = baseCritChance + eqCrit;

            int playerHp = 100, playerMaxHp = 100;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && player.TryGetComponent<Health>(out var h))
            {
                playerHp = h.CurrentHealth;
                playerMaxHp = h.MaxHealth;
            }

            MaxHP = playerMaxHp + eqHp;
            CurrentHP = Mathf.Clamp(playerHp, 0, MaxHP);
            MaxMana = baseMaxMana + eqMana;
            CurrentMana = Mathf.Clamp(currentMana, 0, MaxMana);

            OnStatsUpdated?.Invoke();
        }

        public void AddPermanentPower(int atkBonus, int strBonus)
        {
            baseAttack += Mathf.Max(0, atkBonus);
            baseStrength += Mathf.Max(0, strBonus);
            Recalculate(EquipmentManager.Instance);
        }

        public void AddXP(int amount)
        {
            if (amount <= 0) return;
            currentXP += amount;
            bool leveledUp = false;
            while (currentXP >= xpToNextLevel)
            {
                currentXP -= xpToNextLevel;
                baseLevel++;
                baseStrength += 3;
                baseAgility += 2;
                baseAttack += 4;
                baseDefense += 3;
                xpToNextLevel = Mathf.RoundToInt(xpToNextLevel * 1.35f);
                leveledUp = true;
            }
            if (leveledUp)
            {
                Recalculate(EquipmentManager.Instance);
                OnLevelUp?.Invoke(Level);
                LevelUpBrushTornado.SpawnOnPlayer(Level);
            }
            else
            {
                OnStatsUpdated?.Invoke();
            }
        }

        public string GetHeroName() => ArkonCharacterSelectScreen.SelectedCharacterName;
        public string GetHeroClass() => ArkonCharacterSelectScreen.SelectedCharacterClass;
    }
}
