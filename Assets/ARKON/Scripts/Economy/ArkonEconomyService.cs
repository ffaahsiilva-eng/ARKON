using System;
using System.Collections.Generic;
using UnityEngine;
using Survival2D.Inventory;
using Arkon.NPCs;

namespace Arkon.Economy
{
    public enum TransactionOperationType
    {
        SellToNpc,
        BuyFromNpc
    }

    [Serializable]
    public class ArkonTransactionRecord
    {
        public string transactionId;
        public string playerId;
        public string npcId;
        public string itemId;
        public int quantity;
        public long unitPriceBetaCoin;
        public long totalValueBetaCoin;
        public string timestampUtc;
        public TransactionOperationType operationType;
    }

    public struct SaleValidationResult
    {
        public bool success;
        public string message;
        public long totalBetaCoinReceived;
        public long newPlayerBalance;
        public ArkonTransactionRecord record;
    }

    /// <summary>
    /// Server-authoritative atomic economy service for BetaCoin sales to NPCs (e.g., Gareth).
    /// Prevents duplicate requests, never trusts client prices, and rolls back if any step fails.
    /// </summary>
    public class ArkonEconomyService : MonoBehaviour
    {
        public static ArkonEconomyService Instance { get; private set; }
        public static event Action<ArkonTransactionRecord> OnTransactionRecorded;

        private readonly List<ArkonTransactionRecord> transactionLog = new List<ArkonTransactionRecord>();
        private readonly HashSet<string> processedRequestIds = new HashSet<string>();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public IReadOnlyList<ArkonTransactionRecord> GetTransactionLog() => transactionLog;

        /// <summary>
        /// Executes the 9-step atomic server-side sale:
        /// 1. Deduplicate requestId
        /// 2. Validate player inventory quantity
        /// 3. Validate NPC accepts product
        /// 4. Validate NPC budget & capacity
        /// 5. Calculate total from server config
        /// 6. Remove items from inventory
        /// 7. Add BetaCoin to wallet
        /// 8. Record transaction
        /// 9. Return synced result
        /// </summary>
        public SaleValidationResult ExecuteSellToNpcServer(
            string playerId,
            InventoryManager inventory,
            CurrencyManager wallet,
            ArkonNpcController npc,
            string itemId,
            int quantity,
            string requestId)
        {
            if (!string.IsNullOrEmpty(requestId) && !processedRequestIds.Add(requestId))
            {
                return new SaleValidationResult
                {
                    success = false,
                    message = "Requisição duplicada ignorada pelo servidor.",
                    newPlayerBalance = wallet != null ? wallet.Zen : 0
                };
            }

            if (inventory == null || wallet == null || npc == null || string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                return new SaleValidationResult
                {
                    success = false,
                    message = "Você não possui esse item.",
                    newPlayerBalance = wallet != null ? wallet.Zen : 0
                };
            }

            int ownedCount = CountItemInInventory(inventory, itemId);
            if (ownedCount < quantity)
            {
                return new SaleValidationResult
                {
                    success = false,
                    message = "Você não possui esse item.",
                    newPlayerBalance = wallet.Zen
                };
            }

            var rule = npc.GetRule(itemId);
            if (rule == null)
            {
                return new SaleValidationResult
                {
                    success = false,
                    message = "Este comerciante não compra esse produto.",
                    newPlayerBalance = wallet.Zen
                };
            }

            if (!npc.TryConsumeBudgetAndCapacityServer(itemId, quantity, out long unitPrice, out string failReason))
            {
                return new SaleValidationResult
                {
                    success = false,
                    message = failReason,
                    newPlayerBalance = wallet.Zen
                };
            }

            long totalValue = unitPrice * quantity;

            // Atomic item removal with rollback guard
            if (!TryRemoveItemQuantity(inventory, itemId, quantity))
            {
                // Rollback NPC budget/capacity
                npc.ApplySyncedState(npc.RemainingBudgetBetaCoin + totalValue, npc.CurrentStoredUnits - quantity);
                rule.currentBoughtCount = Math.Max(0, rule.currentBoughtCount - quantity);
                return new SaleValidationResult
                {
                    success = false,
                    message = "Você não possui esse item.",
                    newPlayerBalance = wallet.Zen
                };
            }

            wallet.AddZen(totalValue);
            inventory.SaveAll();

            var record = new ArkonTransactionRecord
            {
                transactionId = Guid.NewGuid().ToString("N"),
                playerId = string.IsNullOrEmpty(playerId) ? "local_player" : playerId,
                npcId = npc.Definition != null ? npc.Definition.npcId : npc.gameObject.name,
                itemId = itemId,
                quantity = quantity,
                unitPriceBetaCoin = unitPrice,
                totalValueBetaCoin = totalValue,
                timestampUtc = DateTime.UtcNow.ToString("o"),
                operationType = TransactionOperationType.SellToNpc
            };

            transactionLog.Add(record);
            OnTransactionRecorded?.Invoke(record);

            return new SaleValidationResult
            {
                success = true,
                message = $"Venda realizada com sucesso!\nVocê recebeu {totalValue} BetaCoin.",
                totalBetaCoinReceived = totalValue,
                newPlayerBalance = wallet.Zen,
                record = record
            };
        }

        public static int CountItemInInventory(InventoryManager inv, string itemId)
        {
            if (inv == null) return 0;
            int total = 0;
            for (int i = 0; i < inv.Capacity; i++)
            {
                var slot = inv.GetSlot(i);
                if (slot != null && slot.IsValid && slot.itemId == itemId)
                    total += slot.quantity;
            }
            return total;
        }

        private static bool TryRemoveItemQuantity(InventoryManager inv, string itemId, int quantityToRemove)
        {
            if (CountItemInInventory(inv, itemId) < quantityToRemove) return false;

            int remaining = quantityToRemove;
            for (int i = 0; i < inv.Capacity && remaining > 0; i++)
            {
                var slot = inv.GetSlot(i);
                if (slot == null || !slot.IsValid || slot.itemId != itemId) continue;

                int take = Mathf.Min(remaining, slot.quantity);
                slot.quantity -= take;
                remaining -= take;

                if (slot.quantity <= 0)
                    inv.RemoveAt(i);
                else
                    inv.TryPlaceAt(i, slot);
            }
            return remaining == 0;
        }
    }
}
