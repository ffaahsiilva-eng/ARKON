using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arkon.NPCs
{
    [Serializable]
    public class NpcPurchaseRule
    {
        public string itemId;
        public long unitPriceBetaCoin = 10;
        public int maxBuyQuantity = 200;
        public int currentBoughtCount;
    }

    [CreateAssetMenu(fileName = "ArkonNpc_", menuName = "ARKON/NPC Definition")]
    public class ArkonNpcDefinition : ScriptableObject
    {
        [Header("Identidade")]
        public string npcId = "npc_gareth";
        public string npcName = "Gareth";
        public string profession = "Comerciante";
        public Sprite sprite;
        public RuntimeAnimatorController animatorController;

        [Header("Mundo e Interação")]
        public Vector3 worldPosition = new Vector3(0f, 0f, 0f);
        public float interactionDistance = 3.0f;

        [Header("Diálogo e Estabelecimento")]
        [TextArea(3, 5)]
        public string initialDialogue =
            "Saudações, viajante! Tenho interesse em mercadorias de qualidade. Se possui produtos para negociar, podemos fazer bons negócios.";
        public string establishmentType = "Mercado Geral";
        public string tradeCategory = "Recursos e Matérias-Primas";

        [Header("Economia e Regras de Compra")]
        public long initialBudgetBetaCoin = 25000;
        public int maxStorageCapacity = 1600;
        public List<NpcPurchaseRule> acceptedProducts = new List<NpcPurchaseRule>();
    }

    /// <summary>
    /// Shared world NPC component (e.g., Gareth) that holds authoritative server budget/stock
    /// and validates interaction distance when a player presses E.
    /// </summary>
    public class ArkonNpcController : MonoBehaviour
    {
        [SerializeField] private ArkonNpcDefinition definition;
        [SerializeField] private long remainingBudgetBetaCoin = 25000;
        [SerializeField] private int currentStoredUnits;

        public ArkonNpcDefinition Definition => definition;
        public long RemainingBudgetBetaCoin => remainingBudgetBetaCoin;
        public int CurrentStoredUnits => currentStoredUnits;

        private readonly Dictionary<string, NpcPurchaseRule> runtimeRules = new Dictionary<string, NpcPurchaseRule>();

        private void Awake()
        {
            InitializeFromDefinition();
        }

        public void AssignDefinition(ArkonNpcDefinition def)
        {
            definition = def;
            InitializeFromDefinition();
        }

        public void InitializeFromDefinition()
        {
            if (definition == null) return;
            remainingBudgetBetaCoin = definition.initialBudgetBetaCoin;
            runtimeRules.Clear();
            for (int i = 0; i < definition.acceptedProducts.Count; i++)
            {
                var r = definition.acceptedProducts[i];
                if (r == null || string.IsNullOrEmpty(r.itemId)) continue;
                runtimeRules[r.itemId] = new NpcPurchaseRule
                {
                    itemId = r.itemId,
                    unitPriceBetaCoin = r.unitPriceBetaCoin,
                    maxBuyQuantity = r.maxBuyQuantity,
                    currentBoughtCount = r.currentBoughtCount
                };
            }
        }

        public bool ValidateInteractionDistance(Vector3 playerPosition)
        {
            float maxDist = definition != null ? definition.interactionDistance : 3.0f;
            return Vector3.Distance(transform.position, playerPosition) <= maxDist + 0.35f;
        }

        public NpcPurchaseRule GetRule(string itemId)
        {
            runtimeRules.TryGetValue(itemId, out var rule);
            return rule;
        }

        public IReadOnlyCollection<NpcPurchaseRule> GetAllRules() => runtimeRules.Values;

        public bool TryConsumeBudgetAndCapacityServer(string itemId, int quantity, out long unitPrice, out string failReason)
        {
            unitPrice = 0;
            failReason = null;

            if (!runtimeRules.TryGetValue(itemId, out var rule))
            {
                failReason = "Este comerciante não compra esse produto.";
                return false;
            }

            if (rule.currentBoughtCount + quantity > rule.maxBuyQuantity)
            {
                failReason = "O comerciante atingiu seu limite de compras.";
                return false;
            }

            if (definition != null && currentStoredUnits + quantity > definition.maxStorageCapacity)
            {
                failReason = "O comerciante atingiu seu limite de compras.";
                return false;
            }

            long total = rule.unitPriceBetaCoin * quantity;
            if (remainingBudgetBetaCoin < total)
            {
                failReason = "O comerciante atingiu seu limite de compras.";
                return false;
            }

            unitPrice = rule.unitPriceBetaCoin;
            remainingBudgetBetaCoin -= total;
            currentStoredUnits += quantity;
            rule.currentBoughtCount += quantity;
            return true;
        }

        public void ApplySyncedState(long budget, int storedUnits)
        {
            remainingBudgetBetaCoin = Math.Max(0, budget);
            currentStoredUnits = Math.Max(0, storedUnits);
        }
    }
}
