using System;
using System.Collections.Generic;
using UnityEngine;
using Survival2D.UI;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Manages the 12 MMORPG equipment slots, slot-type validation, equipping/unequipping/replacing,
    /// character appearance sync (SwordAttachPivot), and CharacterStats recalculation.
    /// </summary>
    public class EquipmentManager : MonoBehaviour
    {
        public static EquipmentManager Instance { get; private set; }

        private readonly Dictionary<EquipSlotType, InventoryItem> equipped = new Dictionary<EquipSlotType, InventoryItem>();
        public IReadOnlyDictionary<EquipSlotType, InventoryItem> EquippedItems => equipped;

        public event Action<EquipSlotType> OnEquipmentChanged;
        public event Action<string> OnActionFeedback;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        public InventoryItem GetEquipped(EquipSlotType slot)
        {
            equipped.TryGetValue(slot, out var item);
            return item;
        }

        public bool HasWeaponEquipped()
        {
            var w = GetEquipped(EquipSlotType.Arma);
            return w != null && w.IsValid;
        }

        public bool HasShieldEquipped()
        {
            var s = GetEquipped(EquipSlotType.Escudo);
            return s != null && s.IsValid;
        }

        public void InitializeDefaults()
        {
            equipped.Clear();
            EnsureStarterSwordEquipped();
            EnsureStarterShieldEquipped();
            EnsureStarterWingsEquipped();
            SyncPlayerAppearance();
            CharacterStats.Instance?.Recalculate(this);
            OnEquipmentChanged?.Invoke(EquipSlotType.Arma);
            OnEquipmentChanged?.Invoke(EquipSlotType.Escudo);
        }

        public void LoadFromSave(List<(EquipSlotType slot, InventoryItem item)> entries)
        {
            equipped.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].slot != EquipSlotType.None && entries[i].item != null && entries[i].item.IsValid)
                {
                    equipped[entries[i].slot] = entries[i].item;
                }
            }
            EnsureStarterSwordEquipped();
            EnsureStarterShieldEquipped();
            EnsureStarterWingsEquipped();
            SyncPlayerAppearance();
            CharacterStats.Instance?.Recalculate(this);
            OnEquipmentChanged?.Invoke(EquipSlotType.None);
        }

        private void EnsureStarterSwordEquipped()
        {
            if (HasWeaponEquipped()) return;
            ItemDatabase.EnsureInitialized();
            if (ItemDatabase.Get(ItemDatabase.MainSwordId) != null)
            {
                equipped[EquipSlotType.Arma] = new InventoryItem(ItemDatabase.MainSwordId, 1);
            }
        }

        private void EnsureStarterShieldEquipped()
        {
            if (HasShieldEquipped()) return;
            ItemDatabase.EnsureInitialized();
            if (ItemDatabase.Get(ItemDatabase.MainShieldId) != null)
            {
                equipped[EquipSlotType.Escudo] = new InventoryItem(ItemDatabase.MainShieldId, 1);
            }
        }

        private void EnsureStarterWingsEquipped()
        {
            if (HasWingsEquipped()) return;
            ItemDatabase.EnsureInitialized();
            if (ItemDatabase.Get(ItemDatabase.MainWingsId) != null)
            {
                equipped[EquipSlotType.Asas] = new InventoryItem(ItemDatabase.MainWingsId, 1);
            }
        }

        public bool HasWingsEquipped()
        {
            return equipped.TryGetValue(EquipSlotType.Asas, out var item) && item != null && item.IsValid;
        }

        public bool IsCompatible(InventoryItem item, EquipSlotType targetSlot)
        {
            if (item == null || !item.IsValid || targetSlot == EquipSlotType.None) return false;
            if (item.Data.equipSlot == targetSlot) return true;

            // Allow rings in either ring slot
            bool isRingItem = item.Data.equipSlot == EquipSlotType.AnelEsquerdo || item.Data.equipSlot == EquipSlotType.AnelDireito;
            bool isRingSlot = targetSlot == EquipSlotType.AnelEsquerdo || targetSlot == EquipSlotType.AnelDireito;
            return isRingItem && isRingSlot;
        }

        public bool TryEquipFromBag(int bagIndex, EquipSlotType targetSlot = EquipSlotType.None)
        {
            var inv = InventoryManager.Instance;
            if (inv == null) return false;

            InventoryItem item = inv.GetSlot(bagIndex);
            if (item == null || !item.IsValid || !item.Data.IsEquippable)
            {
                OnActionFeedback?.Invoke("Este item não pode ser equipado.");
                return false;
            }

            if (targetSlot == EquipSlotType.None) targetSlot = item.Data.equipSlot;
            if (!IsCompatible(item, targetSlot))
            {
                OnActionFeedback?.Invoke($"Item incompatível com o slot {targetSlot}.");
                return false;
            }

            InventoryItem previous = GetEquipped(targetSlot);
            inv.RemoveAt(bagIndex);

            if (previous != null && previous.IsValid)
            {
                if (!inv.TryPlaceAt(bagIndex, previous))
                {
                    // Put back if placement failed
                    if (!inv.TryAddItem(previous, out _))
                    {
                        inv.TryPlaceAt(bagIndex, item);
                        OnActionFeedback?.Invoke("Sem espaço suficiente na mochila para substituir!");
                        return false;
                    }
                }
            }

            equipped[targetSlot] = item;
            SyncPlayerAppearance();
            CharacterStats.Instance?.Recalculate(this);
            OnEquipmentChanged?.Invoke(targetSlot);
            inv.SaveAll();
            OnActionFeedback?.Invoke($"{item.GetDisplayTitle()} equipado!");
            return true;
        }

        public bool TryUnequipToBag(EquipSlotType slot, int preferredBagIndex = -1)
        {
            var inv = InventoryManager.Instance;
            if (inv == null) return false;

            InventoryItem current = GetEquipped(slot);
            if (current == null || !current.IsValid) return false;

            if (preferredBagIndex >= 0)
            {
                if (!inv.TryPlaceAt(preferredBagIndex, current))
                {
                    if (!inv.HasFreeSpace())
                    {
                        OnActionFeedback?.Invoke("Mochila cheia! Não foi possível desequipar.");
                        return false;
                    }
                    inv.TryAddItem(current, out _);
                }
            }
            else
            {
                if (!inv.TryAddItem(current, out _))
                {
                    OnActionFeedback?.Invoke("Mochila cheia! Não foi possível desequipar.");
                    return false;
                }
            }

            equipped.Remove(slot);
            SyncPlayerAppearance();
            CharacterStats.Instance?.Recalculate(this);
            OnEquipmentChanged?.Invoke(slot);
            inv.SaveAll();
            OnActionFeedback?.Invoke($"{current.GetDisplayTitle()} movido para a bolsa.");
            return true;
        }

        public void SyncPlayerAppearance()
        {
            bool weaponOn = HasWeaponEquipped();
            bool shieldOn = HasShieldEquipped();
            bool wingsOn = HasWingsEquipped();
            ArkonInventoryWindow.SetSwordEquippedState(weaponOn);
            ArkonInventoryWindow.SetShieldEquippedState(shieldOn);

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "SwordAttachPivot")
                    {
                        t.gameObject.SetActive(weaponOn);
                    }
                    else if (t.name == "ShieldAttachPivot")
                    {
                        t.gameObject.SetActive(shieldOn);
                    }
                    else if (t.name == "WingsAttachPivot")
                    {
                        t.gameObject.SetActive(wingsOn);
                    }
                }
            }
        }
    }
}
