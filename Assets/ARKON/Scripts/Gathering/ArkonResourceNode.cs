using System;
using UnityEngine;
using Survival2D.Inventory;
using Arkon.Professions;

namespace Arkon.Gathering
{
    public enum ResourceNodeKind
    {
        Arvore,
        Minerio
    }

    /// <summary>
    /// 2D interactive resource node (Tree -> wood / Lenhador, Ore -> iron_ore / Minerador).
    /// Server-authoritative validation prevents two players from claiming the same resource unit.
    /// </summary>
    public class ArkonResourceNode : MonoBehaviour
    {
        [Header("Identificação do Recurso")]
        public string nodeId = "tree_01";
        public ResourceNodeKind nodeKind = ResourceNodeKind.Arvore;
        public string producedItemId = "wood";
        public string professionId = "lenhador";

        [Header("Quantidade, Tempo e Regeneração")]
        public int maxQuantity = 3;
        public int availableQuantity = 3;
        public float gatherTimeSeconds = 1.5f;
        public float respawnTimeSeconds = 15f;
        public float interactionDistance = 2.6f;
        public int xpPerGather = 25;

        [Header("Visual 2D")]
        public SpriteRenderer spriteRenderer;

        private float respawnTimer;
        private readonly object gatherLock = new object();

        public event Action<int> OnQuantityChanged;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (nodeKind == ResourceNodeKind.Arvore)
            {
                producedItemId = "wood";
                professionId = "lenhador";
            }
            else
            {
                producedItemId = "iron_ore";
                professionId = "minerador";
            }
        }

        private void Update()
        {
            if (availableQuantity <= 0)
            {
                respawnTimer += Time.deltaTime;
                if (respawnTimer >= respawnTimeSeconds)
                {
                    respawnTimer = 0f;
                    SetQuantityServer(maxQuantity);
                }
            }
        }

        public bool ValidateAndGatherServer(
            Vector3 playerPosition,
            InventoryManager inventory,
            ArkonProfessionService professionService,
            out string feedback)
        {
            lock (gatherLock)
            {
                if (Vector3.Distance(transform.position, playerPosition) > interactionDistance + 0.35f)
                {
                    feedback = "Você está muito longe do recurso.";
                    return false;
                }

                if (availableQuantity <= 0)
                {
                    feedback = "Recurso esgotado. Aguarde a regeneração.";
                    return false;
                }

                if (inventory == null || !inventory.HasFreeSpace())
                {
                    feedback = "Inventário cheio.";
                    return false;
                }

                // Atomic unit reservation so two players never receive the same unit
                availableQuantity--;
                if (availableQuantity <= 0) respawnTimer = 0f;

                var item = new InventoryItem(producedItemId, 1);
                if (!inventory.TryAddItem(item, out _))
                {
                    availableQuantity++;
                    feedback = "Falha ao adicionar item no inventário.";
                    return false;
                }

                inventory.SaveAll();
                professionService?.GrantProfessionXpServer(professionId, xpPerGather, $"Coleta de {producedItemId}");
                UpdateVisualState();
                OnQuantityChanged?.Invoke(availableQuantity);

                feedback = $"Coletou 1x {producedItemId} (+{xpPerGather} XP {professionId}).";
                return true;
            }
        }

        public void SetQuantityServer(int qty)
        {
            availableQuantity = Mathf.Clamp(qty, 0, maxQuantity);
            UpdateVisualState();
            OnQuantityChanged?.Invoke(availableQuantity);
        }

        public void ApplySyncedQuantity(int qty)
        {
            availableQuantity = Mathf.Clamp(qty, 0, maxQuantity);
            UpdateVisualState();
        }

        private void UpdateVisualState()
        {
            if (spriteRenderer == null) return;
            Color c = spriteRenderer.color;
            c.a = availableQuantity > 0 ? 1f : 0.30f;
            spriteRenderer.color = c;
        }
    }
}
